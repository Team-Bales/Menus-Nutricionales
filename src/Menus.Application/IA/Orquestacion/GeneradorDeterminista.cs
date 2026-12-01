using System.Globalization;
using Menus.Application.IA.Proveedores;
using Menus.Domain.Nomenclators;

namespace Menus.Application.IA.Orquestacion;

/// <summary>
/// El camino sin modelo (#328, contrato de IA §7): explica una valoración con una plantilla hecha a partir de las
/// cifras de los bloques <c>valoracion</c> y <c>aceptacion</c>. Es lo que ve el paciente y el respaldo del
/// nutricionista cuando la IA está apagada, falla o se descarta su respuesta.
/// </summary>
/// <remarks>
/// <para>
/// <b>Qué dice:</b> el resultado (de 1 a 5, y si está por encima, en o por debajo del valor intermedio), la aceptación
/// global y por nivel calórico, el nivel peor aceptado y los ítems más rechazados.
/// </para>
/// <para>
/// <b>Qué no dice:</b> no recomienda nada ni interpreta causas. Un texto de plantilla que aconseje sería inventar, y
/// por eso <see cref="TareaIA.SugerirAcciones"/> y <see cref="TareaIA.GuionParaPaciente"/> no tienen determinista.
/// </para>
/// <para>
/// <b>De dónde salen los datos:</b> los números, de <see cref="BloqueDeContexto.Cifras"/>, con las claves de los
/// proveedores del #325. Los nombres de los ítems rechazados no caben en las cifras, así que se leen de la última frase
/// del resumen de <c>aceptacion</c>, que empieza por <see cref="ProveedorDeAceptacion.PrefijoDeRechazados"/>. Un
/// bloque sin las cifras que necesita se trata como si no estuviera.
/// </para>
/// <para>
/// La salida es estable: el mismo bloque da siempre el mismo texto, sin depender de la cultura del servidor.
/// </para>
/// </remarks>
internal sealed class GeneradorDeterminista : IGeneradorDeterminista
{
    /// <summary>El resumen cuando no hay ni valoración ni aceptación.</summary>
    internal const string SinDatos = "Todavía no hay datos suficientes para explicar esta valoración.";

    /// <summary>Lo que se añade cuando hay valoración pero no consumos hasta el día en que se valoró.</summary>
    internal const string SinConsumos =
        "Todavía no hay consumos registrados de este menú hasta el día de la valoración, así que no se puede explicar la aceptación.";

    /// <summary>Título de la sección del resultado.</summary>
    internal const string TituloResultado = "Resultado";

    /// <summary>Título de la sección de la aceptación.</summary>
    internal const string TituloAceptacion = "Aceptación del menú";

    /// <summary>Título de la sección de los ítems rechazados.</summary>
    internal const string TituloRechazados = "Ítems rechazados";

    /// <summary>Desde este porcentaje la aceptación es alta.</summary>
    internal const int AceptacionAlta = 75;

    /// <summary>Desde este porcentaje la aceptación es media; por debajo, baja.</summary>
    internal const int AceptacionMedia = 50;

    /// <inheritdoc />
    public RespuestaIADto Explicar(IReadOnlyList<BloqueDeContexto> bloques)
    {
        ArgumentNullException.ThrowIfNull(bloques);

        var valoracion = LeerValoracion(bloques.FirstOrDefault(b => b.Fuente == ProveedorDeValoracion.NombreFuente));
        var aceptacion = LeerAceptacion(bloques.FirstOrDefault(b => b.Fuente == ProveedorDeAceptacion.NombreFuente));

        var resumen = new List<string>();
        var secciones = new List<SeccionDto>();
        var fuentes = new List<string>();

        if (valoracion is { } v)
        {
            fuentes.Add(ProveedorDeValoracion.NombreFuente);
            resumen.Add($"La valoración nutricional del menú fue «{v.Nombre}» ({v.Valor} de {v.Maximo}), un resultado {Calificacion(v)}.");
            secciones.Add(new SeccionDto(TituloResultado, SeccionDeResultado(v)));
        }

        if (aceptacion is { } a)
        {
            fuentes.Add(ProveedorDeAceptacion.NombreFuente);
            resumen.Add($"{Global(a.Global)}, una aceptación {Nivel(a.Global.Porcentaje)}.");
            secciones.Add(new SeccionDto(TituloAceptacion, SeccionDeAceptacion(a)));
            if (SeccionDeRechazados(a) is { } rechazados)
            {
                secciones.Add(new SeccionDto(TituloRechazados, rechazados));
            }
        }
        else if (valoracion is not null)
        {
            resumen.Add(SinConsumos);
        }

        return new RespuestaIADto(
            resumen.Count == 0 ? SinDatos : string.Join(' ', resumen),
            secciones,
            [],
            [],
            fuentes,
            GeneradoPorIA: false);
    }

    // ---- lectura de los bloques ----

    private static Resultado? LeerValoracion(BloqueDeContexto? bloque)
    {
        if (bloque is null
            || !bloque.Cifras.TryGetValue("valoracion.valor", out var valor)
            || !bloque.Cifras.TryGetValue("valoracion.maximo", out var maximo))
        {
            return null;
        }

        var resultado = ResultadoNutricional.Todos.FirstOrDefault(r => r.Valor == (int)valor);
        return resultado is null ? null : new Resultado(resultado.Nombre, resultado.Valor, (int)maximo);
    }

    private static Aceptacion? LeerAceptacion(BloqueDeContexto? bloque)
    {
        if (bloque is null || LeerTasa(bloque, "aceptacion.global") is not { } global)
        {
            return null;
        }

        // En el orden del catálogo (bajo, medio, alto), como los escribe el proveedor.
        var niveles = NivelCalorico.Todos
            .Select(n => (n.Nombre, Tasa: LeerTasa(bloque, $"aceptacion.nivel.{n.Nombre.ToLowerInvariant()}")))
            .Where(n => n.Tasa is not null)
            .Select(n => (n.Nombre, n.Tasa!.Value))
            .ToList();

        var inicio = bloque.Resumen.IndexOf(ProveedorDeAceptacion.PrefijoDeRechazados, StringComparison.Ordinal);
        var rechazados = inicio < 0
            ? null
            : bloque.Resumen[(inicio + ProveedorDeAceptacion.PrefijoDeRechazados.Length)..].TrimEnd().TrimEnd('.');

        return new Aceptacion(global, niveles, rechazados);
    }

    private static Tasa? LeerTasa(BloqueDeContexto bloque, string clave)
        => bloque.Cifras.TryGetValue($"{clave}.porcentaje", out var porcentaje)
            && bloque.Cifras.TryGetValue($"{clave}.aceptados", out var aceptados)
            && bloque.Cifras.TryGetValue($"{clave}.total", out var total)
                ? new Tasa((int)porcentaje, (int)aceptados, (int)total)
                : null;

    // ---- plantilla ----

    private static int Intermedio(Resultado resultado) => (resultado.Maximo + 1) / 2;

    private static string Calificacion(Resultado resultado)
        => resultado.Valor.CompareTo(Intermedio(resultado)) switch
        {
            > 0 => "favorable",
            0 => "intermedio",
            _ => "desfavorable",
        };

    private static string SeccionDeResultado(Resultado resultado)
    {
        var intermedio = Intermedio(resultado);
        var posicion = resultado.Valor.CompareTo(intermedio) switch
        {
            > 0 => $"está por encima del valor intermedio ({intermedio})",
            0 => "es el valor intermedio",
            _ => $"está por debajo del valor intermedio ({intermedio})",
        };
        return $"El resultado se mide de 1 a {resultado.Maximo}. «{resultado.Nombre}» ({resultado.Valor}) {posicion}.";
    }

    private static string Nivel(int porcentaje)
        => porcentaje >= AceptacionAlta ? "alta" : porcentaje >= AceptacionMedia ? "media" : "baja";

    private static string Global(Tasa global)
        => $"Se aceptó el {Porcentaje(global)} de los ítems servidos ({Conteo(global)})";

    private static string SeccionDeAceptacion(Aceptacion aceptacion)
    {
        var texto = $"{Global(aceptacion.Global)}.";
        if (aceptacion.Niveles.Count > 0)
        {
            texto += $" Por nivel calórico: {string.Join("; ", aceptacion.Niveles.Select(n => $"{n.Nombre} {Porcentaje(n.Tasa)} ({Conteo(n.Tasa)})"))}.";
        }

        // Solo si hay con qué comparar: con un nivel, o con todos iguales, no hay uno peor aceptado.
        if (aceptacion.Niveles.Count < 2)
        {
            return texto;
        }

        var peor = aceptacion.Niveles.MinBy(n => n.Tasa.Porcentaje);
        if (aceptacion.Niveles.Any(n => n.Tasa.Porcentaje > peor.Tasa.Porcentaje))
        {
            texto += $" La aceptación más baja fue en los ítems de nivel {peor.Nombre}.";
        }

        return texto;
    }

    /// <summary>
    /// Los ítems más rechazados, si el proveedor los nombró; si no hubo rechazos, lo dice. Si hubo rechazos que no se
    /// pueden nombrar (ítems que ya no están en el catálogo), no hay sección: no se puede ni nombrarlos ni negarlos.
    /// </summary>
    private static string? SeccionDeRechazados(Aceptacion aceptacion)
    {
        if (!string.IsNullOrWhiteSpace(aceptacion.Rechazados))
        {
            return $"Los ítems más rechazados fueron: {aceptacion.Rechazados}.";
        }

        return aceptacion.Global.Aceptados == aceptacion.Global.Total ? "No se rechazó ningún ítem." : null;
    }

    private static string Porcentaje(Tasa tasa) => string.Create(CultureInfo.InvariantCulture, $"{tasa.Porcentaje} %");

    private static string Conteo(Tasa tasa) => string.Create(CultureInfo.InvariantCulture, $"{tasa.Aceptados} de {tasa.Total}");

    /// <summary>El resultado de la valoración: su nombre, su valor y el máximo de la escala.</summary>
    private readonly record struct Resultado(string Nombre, int Valor, int Maximo);

    /// <summary>Una tasa de aceptación: el porcentaje y los conteos que lo explican.</summary>
    private readonly record struct Tasa(int Porcentaje, int Aceptados, int Total);

    /// <summary>La aceptación global, la de cada nivel calórico con consumos y la frase de los ítems más rechazados.</summary>
    private sealed record Aceptacion(Tasa Global, IReadOnlyList<(string Nombre, Tasa Tasa)> Niveles, string? Rechazados);
}
