using Menus.Application.Comun;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Microsoft.Extensions.Logging;

namespace Menus.Application.IA.Orquestacion;

/// <summary>
/// El orquestador de la IA (#330, contrato de IA §3): une los proveedores de contexto, el constructor y el auditor
/// del prompt, la caché, el modelo y el verificador de cifras, con el camino determinista como respaldo.
/// </summary>
/// <remarks>
/// <para>
/// <b>Con el modelo</b> (<see cref="ConsultarAsync"/>): elige los bloques, los construye, arma el prompt, lo audita,
/// lo busca en la caché, llama al modelo, interpreta su texto y verifica sus cifras.
/// </para>
/// <para>
/// <b>Si algo falla</b> (el modelo no responde, el auditor aborta o el verificador encuentra una cifra que no está en
/// la entrada):
/// <list type="bullet">
/// <item><see cref="TareaIA.ExplicarAnalisis"/> cae al determinista y lo avisa;</item>
/// <item>las otras dos tareas responden «IA no disponible» (503, §7 y §11.1), porque no tienen determinista y una
/// plantilla ahí sería inventar. El §6 decía «con advertencia»; se corrigió a esto (decisión del #330).</item>
/// </list>
/// </para>
/// <para>
/// <b>Sin el modelo</b> (<see cref="ExplicarDeterministaAsync"/>): es lo que ve el paciente, y nunca llama al modelo.
/// </para>
/// <para>
/// <b>El caso.</b> El paciente es el de la valoración. Se arma su <see cref="PacienteSnapshot"/> con su edad, su sala,
/// sus dietas y el consentimiento que registró el paciente (#334): sin fecha queda en
/// <see cref="EstadoConsentimientoIA.NoRegistrado"/>, que se trata como no autorizado. La fecha de referencia de las
/// fechas relativas es la de la valoración, así que el mismo caso da siempre el mismo texto, y la caché lo encuentra.
/// </para>
/// <para>
/// No se registra ni el prompt ni la respuesta (§3). Sí se registra, como aviso, que se cayó al respaldo, con la
/// tarea y la causa (los mensajes de esas excepciones son fijos y no llevan ni el cuerpo del proveedor ni datos del
/// paciente): sin ese rastro, un modelo caído o mal configurado solo se nota porque el texto cambia.
/// </para>
/// </remarks>
internal sealed class ExplicadorIA(
    IPacienteRepository pacientes,
    IDietaRepository dietas,
    ISalaRepository salas,
    IEnumerable<IProveedorDeContexto> proveedores,
    IConstructorDePrompt constructor,
    IAuditorDePrompt auditor,
    IGeneradorDeterminista determinista,
    ICacheDeRespuestasIA cache,
    IAsistenteIA asistente,
    ILogger<ExplicadorIA> logger)
{
    /// <summary>Advertencia cuando la respuesta del modelo no vino en el formato pedido.</summary>
    internal const string AvisoFormato = "La respuesta de la IA no vino con el formato esperado: se muestra como texto.";

    /// <summary>Advertencia cuando <see cref="TareaIA.ExplicarAnalisis"/> cae al determinista.</summary>
    internal const string AvisoRespaldo = "La IA no estuvo disponible: se muestra la explicación automática.";

    /// <summary>Mensaje del 503 de las tareas sin determinista.</summary>
    internal const string MensajeNoDisponible = "La IA no está disponible ahora. Inténtalo de nuevo más tarde.";

    /// <summary>Las fuentes del camino determinista (§7).</summary>
    private static readonly string[] FuentesDeterministas = ["valoracion", "aceptacion"];

    /// <summary>Los bloques por defecto de cada tarea (§4), en orden de prioridad.</summary>
    internal static IReadOnlyList<string> BloquesPorDefecto(TareaIA tarea) => tarea switch
    {
        TareaIA.SugerirAcciones => ["valoracion", "aceptacion", "ficha"],
        _ => FuentesDeterministas,
    };

    /// <summary>Atiende una tarea con el modelo, con el determinista o «IA no disponible» como respaldo.</summary>
    /// <param name="tarea">La tarea.</param>
    /// <param name="valoracion">La valoración del caso.</param>
    /// <param name="fuentesPedidas">Las fuentes que eligió el nutricionista; vacía o nula, las de la tarea.</param>
    /// <param name="pregunta">La pregunta libre, o <see langword="null"/>.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>La respuesta.</returns>
    /// <exception cref="DatoInvalidoException">
    /// Si se pide una fuente que no existe, o si ninguna de las pedidas tiene datos para el caso.
    /// </exception>
    /// <exception cref="ServicioNoDisponibleException">
    /// Si la IA falla en una tarea sin camino determinista (503).
    /// </exception>
    public async Task<RespuestaIADto> ConsultarAsync(
        TareaIA tarea,
        ValoracionNutricional valoracion,
        IReadOnlyList<string>? fuentesPedidas,
        string? pregunta,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(valoracion);
        var fuentes = Fuentes(tarea, fuentesPedidas);
        var caso = await CasoAsync(valoracion, ct);
        var (bloques, advertencias) = await BloquesAsync(fuentes, caso, ct);
        if (bloques.Count == 0)
        {
            throw new DatoInvalidoException("bloques", "Ninguna de las fuentes elegidas tiene datos para esta valoración.");
        }

        try
        {
            return await ConElModeloAsync(tarea, caso, bloques, advertencias, pregunta, ct);
        }
        catch (Exception ex) when (ex is AsistenteIANoDisponibleException or RespuestaNoVerificadaException)
        {
            if (tarea != TareaIA.ExplicarAnalisis)
            {
                logger.LogWarning(ex, "La IA falló en la tarea {Tarea} y no tiene camino determinista: se responde 503.", tarea);
                throw new ServicioNoDisponibleException(MensajeNoDisponible, ex);
            }

            logger.LogWarning(ex, "La IA falló en la tarea {Tarea}: se responde con la explicación determinista.", tarea);
            return await DeterministaAsync(caso, advertencias.Append(AvisoRespaldo).ToList(), ct);
        }
    }

    /// <summary>Explica la valoración con el camino determinista, sin el modelo.</summary>
    /// <param name="valoracion">La valoración.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>La respuesta, con <see cref="RespuestaIADto.GeneradoPorIA"/> en <see langword="false"/>.</returns>
    public async Task<RespuestaIADto> ExplicarDeterministaAsync(ValoracionNutricional valoracion, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(valoracion);
        return await DeterministaAsync(await CasoAsync(valoracion, ct), [], ct);
    }

    private async Task<RespuestaIADto> ConElModeloAsync(
        TareaIA tarea,
        ContextoDeCaso caso,
        IReadOnlyList<BloqueDeContexto> bloques,
        IReadOnlyList<string> advertenciasDeBloques,
        string? pregunta,
        CancellationToken ct)
    {
        var construido = constructor.Construir(tarea, bloques, pregunta);
        auditor.Auditar(construido.Prompt, caso);

        var advertencias = advertenciasDeBloques.Concat(construido.Advertencias).ToList();
        var fuentesUsadas = construido.BloquesUsados.Select(b => b.Fuente).ToList();
        var entrada = construido.Prompt.Sistema + "\n" + construido.Prompt.Usuario;

        // Con una pregunta libre no se usa la caché (§9).
        var usaCache = string.IsNullOrWhiteSpace(pregunta);
        if (usaCache && await cache.ObtenerAsync(tarea, ModoDeRespuesta.Llm, entrada, ct) is { } guardada)
        {
            return ConAdvertencias(guardada, advertencias);
        }

        var texto = await asistente.CompletarAsync(construido.Prompt, ct);
        var interpretacion = InterpreteDeRespuesta.Interpretar(texto);
        var verificacion = VerificadorDeCifras.Verificar(
            interpretacion.TextoVisible,
            construido.BloquesUsados.SelectMany(b => b.Cifras.Values),
            construido.BloquesUsados.Select(b => b.Resumen));
        if (!verificacion.EsConfiable)
        {
            throw new RespuestaNoVerificadaException();
        }

        // La caché guarda la respuesta sin las advertencias de este caso, que se vuelven a calcular en cada consulta.
        var respuesta = new RespuestaIADto(
            interpretacion.Resumen,
            interpretacion.Secciones,
            interpretacion.Recomendaciones,
            interpretacion.FormatoEsperado ? [] : [AvisoFormato],
            fuentesUsadas,
            GeneradoPorIA: true);
        if (usaCache)
        {
            await cache.GuardarAsync(tarea, ModoDeRespuesta.Llm, entrada, respuesta, ct);
        }

        return ConAdvertencias(respuesta, advertencias);
    }

    private async Task<RespuestaIADto> DeterministaAsync(ContextoDeCaso caso, IReadOnlyList<string> advertencias, CancellationToken ct)
    {
        var (bloques, advertenciasDeBloques) = await BloquesAsync(FuentesDeterministas, caso, ct);
        var entrada = string.Join('\n', bloques.Select(b => $"[{b.Fuente}] {b.Resumen}"));

        var respuesta = await cache.ObtenerAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Determinista, entrada, ct);
        if (respuesta is null)
        {
            respuesta = determinista.Explicar(bloques);
            await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Determinista, entrada, respuesta, ct);
        }

        return ConAdvertencias(respuesta, advertencias.Concat(advertenciasDeBloques).ToList());
    }

    /// <summary>
    /// Las fuentes de la consulta, sin repetir y en orden: las pedidas, o las de la tarea si no se pidió ninguna.
    /// </summary>
    /// <exception cref="DatoInvalidoException">Si se pide una fuente que no existe (422, §11.1).</exception>
    private IReadOnlyList<string> Fuentes(TareaIA tarea, IReadOnlyList<string>? pedidas)
    {
        var fuentes = pedidas is { Count: > 0 }
            ? pedidas.Select(f => f.Trim()).Distinct(StringComparer.Ordinal).ToList()
            : [.. BloquesPorDefecto(tarea)];

        var conocidas = proveedores.Select(p => p.Fuente).ToHashSet(StringComparer.Ordinal);
        if (fuentes.FirstOrDefault(f => !conocidas.Contains(f)) is { } desconocida)
        {
            throw new DatoInvalidoException("bloques", $"La fuente «{desconocida}» no existe.");
        }

        return fuentes;
    }

    /// <summary>
    /// Construye los bloques de esas fuentes. Una fuente sin datos para el caso se omite y se avisa (§11.1); las
    /// advertencias de privacidad de los proveedores pasan tal cual.
    /// </summary>
    private async Task<(IReadOnlyList<BloqueDeContexto> Bloques, IReadOnlyList<string> Advertencias)> BloquesAsync(
        IReadOnlyList<string> fuentes,
        ContextoDeCaso caso,
        CancellationToken ct)
    {
        var porFuente = proveedores.GroupBy(p => p.Fuente, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var bloques = new List<BloqueDeContexto>();
        var advertencias = new List<string>();
        foreach (var fuente in fuentes)
        {
            var resultado = await porFuente[fuente].ConstruirAsync(caso, ct);
            if (resultado is not null)
            {
                advertencias.AddRange(resultado.Advertencias);
            }

            if (resultado?.Bloque is { } bloque)
            {
                bloques.Add(bloque);
            }
            else
            {
                advertencias.Add($"La fuente «{fuente}» no tiene datos para esta valoración.");
            }
        }

        return (bloques, advertencias.Distinct(StringComparer.Ordinal).ToList());
    }

    /// <summary>El caso de la valoración: su paciente, con lo que necesitan los proveedores y el auditor.</summary>
    private async Task<ContextoDeCaso> CasoAsync(ValoracionNutricional valoracion, CancellationToken ct)
    {
        var paciente = await pacientes.GetByIdAsync(valoracion.PacienteId, ct)
            ?? throw new NoEncontradoException("paciente", valoracion.PacienteId);
        var susDietas = await dietas.GetByIdsAsync([.. paciente.Dietas.Select(d => d.DietaId)], ct);
        var sala = await salas.GetByIdAsync(paciente.SalaId, ct)
            ?? throw new NoEncontradoException("sala", paciente.SalaId);

        var snapshot = new PacienteSnapshot
        {
            Id = paciente.Id,
            Nombre = paciente.Nombre,
            Edad = paciente.Edad,
            SalaId = paciente.SalaId,
            SalaNombre = sala.Nombre,
            ConsentimientoIA = paciente.FechaConsentimientoIA is null
                ? EstadoConsentimientoIA.NoRegistrado
                : paciente.ConsentimientoIA ? EstadoConsentimientoIA.Si : EstadoConsentimientoIA.No,

            // La dieta no tiene un tipo clínico en el modelo: «dieta» es el tipo genérico que usa el transformador.
            Dietas = susDietas.GroupBy(d => d.Nombre, StringComparer.Ordinal).ToDictionary(g => g.Key, _ => "dieta", StringComparer.Ordinal),
        };

        return new ContextoDeCaso(
            [snapshot],
            DateOnly.FromDateTime(valoracion.FechaValoracion),
            valoracionId: valoracion.Id,
            pacienteId: paciente.Id,
            menuId: valoracion.MenuId);
    }

    private static RespuestaIADto ConAdvertencias(RespuestaIADto respuesta, IReadOnlyList<string> advertencias)
        => advertencias.Count == 0
            ? respuesta
            : new RespuestaIADto(
                respuesta.Resumen,
                respuesta.Secciones,
                respuesta.Recomendaciones,
                [.. advertencias.Concat(respuesta.Advertencias).Distinct(StringComparer.Ordinal)],
                respuesta.FuentesUsadas,
                respuesta.GeneradoPorIA);

    /// <summary>El verificador encontró en la respuesta una cifra que no está en la entrada (§6).</summary>
    private sealed class RespuestaNoVerificadaException() : Exception("La respuesta de la IA tiene cifras que no están en los datos.");
}
