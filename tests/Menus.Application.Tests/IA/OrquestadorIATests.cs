using Menus.Application.Comun;
using Menus.Application.IA;
using Menus.Application.IA.ConsultarIA;
using Menus.Application.IA.ObtenerExplicacion;
using Menus.Application.IA.Orquestacion;
using Menus.Application.IA.Orquestacion.Provisionales;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Application.Tests.Valoraciones;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas del orquestador de la IA (#330) sin red: con proveedores de contexto y un <see cref="IAsistenteIA"/> falsos,
/// y las piezas provisionales reales. Cubren el camino con el modelo, el determinista, cada respaldo (modelo caído,
/// auditor, verificador), la elección de bloques, la caché y quién puede usar cada tarea.
/// </summary>
public sealed class OrquestadorIATests
{
    private const string NombreDelPaciente = "Juan Pérez Gómez";
    private const string NombreDeSala = "Sala 3B";
    private const string ResumenValoracion = "Valoración nutricional del paciente sobre el menú valorado: Buena (4 de 5).";
    private const string ResumenAceptacion = "Aceptación del paciente en el menú valorado: aceptó el 57 % (4 de 7) de los ítems servidos.";

    /// <summary>La explicación del generador determinista (#328) para esos dos bloques.</summary>
    private const string ResumenDeterminista =
        "La valoración nutricional del menú fue «Buena» (4 de 5), un resultado favorable. "
        + "Se aceptó el 57 % de los ítems servidos (4 de 7), una aceptación media.";
    private const string RespuestaJson =
        """{"resumen": "La valoración fue Buena (4 de 5) y aceptó el 57 % de los ítems.", "secciones": [], "recomendaciones": []}""";

    private static readonly DateTime FechaValoracion = new(2026, 11, 22, 10, 0, 0, DateTimeKind.Utc);

    private readonly BancoDeDietasFalso _banco = new();
    private readonly ValoracionesFalsas _valoraciones;
    private readonly Nutricionista _nutricionista;
    private readonly AsistenteFalso _asistente = new();
    private readonly CacheEnMemoria _cache = new();
    private readonly EspiaDeRegistros<ExplicadorIA> _registros = new();
    private readonly SalaRepositorioFalso _salas = new();
    private readonly Paciente _paciente;
    private readonly ValoracionNutricional _valoracion;
    private readonly Dictionary<string, ProveedorFijo> _proveedores;

    public OrquestadorIATests()
    {
        _valoraciones = new ValoracionesFalsas(_banco);
        var dieta = _banco.Agregar("Hiposódica");
        _nutricionista = _banco.AgregarNutricionista(dieta.Id);
        _paciente = new Paciente(Guid.NewGuid(), NombreDelPaciente, 34, Guid.NewGuid());
        _paciente.InscribirDieta(dieta.Id);
        _banco.Pacientes.Add(_paciente);
        _salas.Registrar(_paciente.SalaId, NombreDeSala);
        var menuId = Guid.NewGuid();
        _banco.Menus.Add(new Menu(
            menuId, dieta.Id, Guid.NewGuid(), DateTime.UtcNow.AddDays(-1), 1, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]));
        _valoracion = new ValoracionNutricional(
            Guid.NewGuid(), menuId, _paciente.Id, Guid.NewGuid(), ResultadoNutricional.Buena.Id, FechaValoracion);
        _valoraciones.Valoraciones.Add(_valoracion);

        _proveedores = new Dictionary<string, ProveedorFijo>
        {
            ["valoracion"] = new("valoracion", BloqueDeValoracion(ResumenValoracion)),
            ["aceptacion"] = new("aceptacion", Bloque(
                "aceptacion",
                ResumenAceptacion,
                ("aceptacion.global.porcentaje", 57),
                ("aceptacion.global.aceptados", 4),
                ("aceptacion.global.total", 7))),
            ["ficha"] = new("ficha", null),
            ["reporte-4"] = new("reporte-4", Bloque("reporte-4", "Desempeño de todos los pacientes: aceptaron el 60 % (9 de 15).", 60, 9, 15)),
        };
        _asistente.Texto = RespuestaJson;
    }

    // ---- con el modelo ----

    [Fact]
    public async Task Explicar_con_el_modelo_usa_los_bloques_por_defecto_y_devuelve_la_respuesta_verificada()
    {
        var respuesta = await Consultar(TareaIA.ExplicarAnalisis);

        Assert.True(respuesta.GeneradoPorIA);
        Assert.Equal("La valoración fue Buena (4 de 5) y aceptó el 57 % de los ítems.", respuesta.Resumen);
        Assert.Equal(["valoracion", "aceptacion"], respuesta.FuentesUsadas);
        Assert.Empty(respuesta.Advertencias);
        Assert.Equal(1, _asistente.Llamadas);
        Assert.Contains(ResumenValoracion, _asistente.UltimoPrompt!.Usuario);
        Assert.Contains("[aceptacion] ", _asistente.UltimoPrompt.Usuario);
    }

    [Fact]
    public async Task Sugerir_agrega_la_ficha_por_defecto_y_avisa_si_no_tiene_datos()
    {
        var respuesta = await Consultar(TareaIA.SugerirAcciones);

        Assert.Equal(["valoracion", "aceptacion"], respuesta.FuentesUsadas);
        Assert.Equal("La fuente «ficha» no tiene datos para esta valoración.", Assert.Single(respuesta.Advertencias));
        Assert.Equal(1, _proveedores["ficha"].Llamadas);
    }

    [Fact]
    public async Task Las_fuentes_pedidas_se_usan_en_su_orden_y_sin_repetir()
    {
        // Las cifras de la respuesta tienen que estar en los bloques elegidos: el 57 % de «aceptacion» no valdría.
        _asistente.Texto = """{"resumen": "Todos los pacientes aceptaron el 60 % y la valoración fue Buena (4 de 5)."}""";

        var respuesta = await Consultar(TareaIA.ExplicarAnalisis, ["reporte-4", "valoracion", "reporte-4"]);

        Assert.True(respuesta.GeneradoPorIA);
        Assert.Equal(["reporte-4", "valoracion"], respuesta.FuentesUsadas);
        Assert.Equal(0, _proveedores["aceptacion"].Llamadas);
    }

    [Fact]
    public async Task Una_lista_de_fuentes_vacia_usa_las_de_la_tarea()
        => Assert.Equal(["valoracion", "aceptacion"], (await Consultar(TareaIA.ExplicarAnalisis, [])).FuentesUsadas);

    [Fact]
    public async Task Si_el_paciente_de_la_valoracion_no_existe_da_404()
    {
        // La valoración apunta al menú real de _valoracion (dieta autorizada) pero a un paciente inexistente:
        // el 404 debe venir del paciente en el explicador, no del menú ni de la autorización.
        var huerfana = new ValoracionNutricional(
            Guid.NewGuid(), _valoracion.MenuId, Guid.NewGuid(), Guid.NewGuid(), ResultadoNutricional.Buena.Id, FechaValoracion);
        _valoraciones.Valoraciones.Add(huerfana);

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Handler()
            .HandleAsync(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, huerfana.Id, null, null), CancellationToken.None));

        Assert.Contains("paciente", error.Message);
    }

    [Fact]
    public async Task Una_fuente_que_no_existe_da_422()
    {
        var error = await Assert.ThrowsAsync<DatoInvalidoException>(() => Consultar(TareaIA.ExplicarAnalisis, ["reporte-99"]));

        Assert.Contains("reporte-99", error.Message);
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task Si_ninguna_fuente_pedida_tiene_datos_da_422()
        => await Assert.ThrowsAsync<DatoInvalidoException>(() => Consultar(TareaIA.SugerirAcciones, ["ficha"]));

    [Fact]
    public async Task Un_texto_que_no_es_el_json_pedido_va_al_resumen_con_un_aviso()
    {
        _asistente.Texto = "La valoración fue Buena (4 de 5).";

        var respuesta = await Consultar(TareaIA.ExplicarAnalisis);

        Assert.True(respuesta.GeneradoPorIA);
        Assert.Equal("La valoración fue Buena (4 de 5).", respuesta.Resumen);
        Assert.Equal(ExplicadorIA.AvisoFormato, Assert.Single(respuesta.Advertencias));
    }

    [Fact]
    public async Task El_guion_trae_sus_pasos_como_secciones()
    {
        _asistente.Texto = """
            ```json
            {"resumen": "Guion", "secciones": [{"titulo": "Paso 1", "texto": "Su valoración fue Buena."}, {"titulo": "Paso 2", "texto": "Aceptó 4 de 7 ítems."}]}
            ```
            """;

        var respuesta = await Consultar(TareaIA.GuionParaPaciente);

        Assert.Equal(["Paso 1", "Paso 2"], respuesta.Secciones.Select(s => s.Titulo));
        Assert.Contains("lenguaje llano", _asistente.UltimoPrompt!.Sistema);
    }

    [Fact]
    public async Task La_pregunta_entra_en_el_prompt()
    {
        await Consultar(TareaIA.SugerirAcciones, pregunta: "¿Qué cambio en la cena?");

        Assert.EndsWith("Pregunta del nutricionista: ¿Qué cambio en la cena?", _asistente.UltimoPrompt!.Usuario);
    }

    // ---- respaldos ----

    [Fact]
    public async Task Explicar_con_una_cifra_inventada_cae_al_determinista_y_lo_avisa()
    {
        _asistente.Texto = """{"resumen": "Aceptó el 75 % de los ítems."}""";

        var respuesta = await Consultar(TareaIA.ExplicarAnalisis);

        Assert.False(respuesta.GeneradoPorIA);
        Assert.Equal(ResumenDeterminista, respuesta.Resumen);
        Assert.Contains(ExplicadorIA.AvisoRespaldo, respuesta.Advertencias);
    }

    [Theory]
    [InlineData(TareaIA.SugerirAcciones)]
    [InlineData(TareaIA.GuionParaPaciente)]
    public async Task Sin_determinista_una_cifra_inventada_da_503(TareaIA tarea)
    {
        _asistente.Texto = """{"resumen": "Aceptó el 75 % de los ítems."}""";

        var error = await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => Consultar(tarea));

        Assert.Equal(ExplicadorIA.MensajeNoDisponible, error.Message);
    }

    [Fact]
    public async Task Con_el_modelo_caido_explicar_cae_al_determinista_y_sugerir_da_503()
    {
        _asistente.Error = new AsistenteIANoDisponibleException("Sin IA.");

        Assert.False((await Consultar(TareaIA.ExplicarAnalisis)).GeneradoPorIA);
        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => Consultar(TareaIA.SugerirAcciones));
    }

    // ---- registro del respaldo ----

    [Fact]
    public async Task Con_el_modelo_caido_explicar_registra_un_aviso_con_la_tarea_y_la_causa()
    {
        _asistente.Error = new AsistenteIANoDisponibleException("El proveedor de IA no respondió a tiempo.");

        await Consultar(TareaIA.ExplicarAnalisis);

        var (nivel, mensaje, excepcion) = Assert.Single(_registros.Registros);
        Assert.Equal(LogLevel.Warning, nivel);
        Assert.Contains(nameof(TareaIA.ExplicarAnalisis), mensaje);
        Assert.Contains("determinista", mensaje);
        Assert.IsType<AsistenteIANoDisponibleException>(excepcion);
    }

    [Fact]
    public async Task Sin_determinista_el_503_tambien_se_registra()
    {
        _asistente.Error = new AsistenteIANoDisponibleException("Sin IA.");

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => Consultar(TareaIA.SugerirAcciones));

        var (nivel, mensaje, _) = Assert.Single(_registros.Registros);
        Assert.Equal(LogLevel.Warning, nivel);
        Assert.Contains(nameof(TareaIA.SugerirAcciones), mensaje);
        Assert.Contains("503", mensaje);
    }

    [Fact]
    public async Task Una_cifra_inventada_se_registra_como_causa_del_respaldo()
    {
        _asistente.Texto = """{"resumen": "Aceptó el 75 % de los ítems."}""";

        await Consultar(TareaIA.ExplicarAnalisis);

        var (_, _, excepcion) = Assert.Single(_registros.Registros);
        Assert.NotNull(excepcion);
        Assert.Contains("cifras", excepcion.Message);
    }

    [Fact]
    public async Task El_registro_del_respaldo_no_incluye_la_respuesta_del_modelo_ni_el_nombre_del_paciente()
    {
        _asistente.Texto = $$"""{"resumen": "Aceptó el 75 % de los ítems de {{NombreDelPaciente}}."}""";

        await Consultar(TareaIA.ExplicarAnalisis, pregunta: "¿Qué pasó con la cena?");

        var todo = string.Join(
            "\n",
            _registros.Registros.Select(r => $"{r.Mensaje} {r.Excepcion}"));
        Assert.DoesNotContain("75 %", todo);
        Assert.DoesNotContain(NombreDelPaciente, todo);
        Assert.DoesNotContain("¿Qué pasó con la cena?", todo);
    }

    [Fact]
    public async Task Cuando_el_modelo_responde_bien_no_se_registra_nada()
    {
        _asistente.Texto = RespuestaJson;

        await Consultar(TareaIA.ExplicarAnalisis);

        Assert.Empty(_registros.Registros);
    }

    [Fact]
    public async Task Si_el_auditor_aborta_no_se_llama_al_modelo()
    {
        // Un proveedor que, por error, deja el nombre del paciente en su resumen.
        _proveedores["valoracion"].Resultado = BloqueDeValoracion($"Valoración de {NombreDelPaciente}: Buena (4 de 5).");

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => Consultar(TareaIA.SugerirAcciones));
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task Una_pregunta_con_el_nombre_del_paciente_tambien_la_para_el_auditor()
    {
        await Assert.ThrowsAsync<ServicioNoDisponibleException>(
            () => Consultar(TareaIA.SugerirAcciones, pregunta: $"¿Qué le pasa a {NombreDelPaciente}?"));
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task Con_el_nombre_de_sala_en_un_bloque_el_auditor_aborta_y_no_llama_al_modelo()
    {
        _proveedores["valoracion"].Resultado = BloqueDeValoracion($"Valoración en {NombreDeSala}: Buena (4 de 5).");

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() => Consultar(TareaIA.SugerirAcciones));
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task La_valoracion_de_un_paciente_de_una_sala_no_registrada_lanza_NoEncontradoException_de_sala()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Paciente Sin Sala", 30, Guid.NewGuid());
        _banco.Pacientes.Add(paciente);
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), _valoracion.MenuId, paciente.Id, Guid.NewGuid(), ResultadoNutricional.Buena.Id, FechaValoracion);
        _valoraciones.Valoraciones.Add(valoracion);

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() =>
            Handler().HandleAsync(
                new ConsultarIAQuery(TareaIA.ExplicarAnalisis, valoracion.Id, null, null), CancellationToken.None));

        Assert.Contains("sala", error.Message);
    }

    [Fact]
    public async Task El_prompt_centinela_no_filtra_datos_del_paciente_y_lleva_la_pregunta()
    {
        await Consultar(TareaIA.SugerirAcciones, pregunta: "¿Qué cambio en la cena?");

        var prompt = _asistente.UltimoPrompt!;
        var completo = prompt.Sistema + "\n" + prompt.Usuario;

        Assert.DoesNotContain(NombreDelPaciente, completo);
        Assert.DoesNotContain(_paciente.Id.ToString(), completo);
        Assert.DoesNotContain(_paciente.SalaId.ToString(), completo);
        Assert.DoesNotContain(NombreDeSala, completo);
        Assert.DoesNotContain("34 años", completo);
        Assert.DoesNotContain("sk-", completo);
        Assert.DoesNotContain("Bearer", completo);
        Assert.DoesNotContain("Authorization", completo);

        Assert.Contains("¿Qué cambio en la cena?", prompt.Usuario);
    }

    // ---- caché ----

    [Fact]
    public async Task La_misma_consulta_sin_pregunta_sale_de_la_cache_sin_llamar_otra_vez_al_modelo()
    {
        var primera = await Consultar(TareaIA.ExplicarAnalisis);
        var segunda = await Consultar(TareaIA.ExplicarAnalisis);

        Assert.Equal(1, _asistente.Llamadas);
        Assert.Equal(primera.Resumen, segunda.Resumen);
        Assert.Contains(_cache.Claves, c => c.Modo == ModoDeRespuesta.Llm);
    }

    [Fact]
    public async Task Con_pregunta_no_se_usa_la_cache()
    {
        await Consultar(TareaIA.SugerirAcciones, pregunta: "¿Y el almuerzo?");
        await Consultar(TareaIA.SugerirAcciones, pregunta: "¿Y el almuerzo?");

        Assert.Equal(2, _asistente.Llamadas);
        Assert.DoesNotContain(_cache.Claves, c => c.Modo == ModoDeRespuesta.Llm);
    }

    // ---- el caso ----

    [Fact]
    public async Task El_caso_lleva_al_paciente_de_la_valoracion_con_sus_dietas_y_la_fecha_de_la_valoracion()
    {
        await Consultar(TareaIA.ExplicarAnalisis);

        var caso = _proveedores["valoracion"].UltimoCaso!;
        var paciente = Assert.Single(caso.Pacientes);
        Assert.Equal(_paciente.Id, paciente.Id);
        Assert.Equal(34, paciente.Edad);
        Assert.Equal(NombreDeSala, paciente.SalaNombre);
        Assert.Equal(["Hiposódica"], paciente.Dietas.Keys);
        Assert.Equal(EstadoConsentimientoIA.NoRegistrado, paciente.ConsentimientoIA);
        Assert.Equal(new DateOnly(2026, 11, 22), caso.FechaReferencia);
        Assert.Equal(_valoracion.Id, caso.ValoracionId);
    }

    [Fact]
    public async Task El_caso_refleja_el_consentimiento_registrado_y_su_revocacion()
    {
        _paciente.RegistrarConsentimientoIA(DateTime.UtcNow, Guid.NewGuid());

        await Consultar(TareaIA.ExplicarAnalisis);

        Assert.Equal(
            EstadoConsentimientoIA.Si,
            Assert.Single(_proveedores["valoracion"].UltimoCaso!.Pacientes).ConsentimientoIA);

        _paciente.RevocarConsentimientoIA(DateTime.UtcNow, Guid.NewGuid());

        await Consultar(TareaIA.ExplicarAnalisis);

        Assert.Equal(
            EstadoConsentimientoIA.No,
            Assert.Single(_proveedores["valoracion"].UltimoCaso!.Pacientes).ConsentimientoIA);
    }

    // ---- manejadores ----

    [Theory]
    [InlineData(RolesUsuario.Paciente)]
    [InlineData(RolesUsuario.Admin)]
    public async Task Solo_un_nutricionista_consulta_la_IA(string rol)
        => await Assert.ThrowsAsync<AccesoDenegadoException>(() => new ConsultarIAHandler(_valoraciones, _banco.MenusRepo, new IdentidadFalsa(rol, _paciente.Id), _banco.NutricionistasRepo, Explicador())
            .HandleAsync(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, _valoracion.Id, null, null), CancellationToken.None));

    [Fact]
    public async Task Consultar_una_valoracion_que_no_existe_da_404()
        => await Assert.ThrowsAsync<NoEncontradoException>(() => Handler()
            .HandleAsync(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, Guid.NewGuid(), null, null), CancellationToken.None));

    [Fact]
    public async Task Consultar_IA_exitoso_quando_el_nutricionista_esta_autorizado_para_la_dieta()
    {
        var respuesta = await Handler().HandleAsync(
            new ConsultarIAQuery(TareaIA.ExplicarAnalisis, _valoracion.Id, null, null), CancellationToken.None);

        Assert.True(respuesta.GeneradoPorIA);
        Assert.Equal(1, _asistente.Llamadas);
    }

    [Fact]
    public async Task Consultar_IA_403_quando_el_nutricionista_no_esta_autorizado_para_la_dieta()
    {
        var intruso = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<AccesoDenegadoException>(() => Handler(intruso)
            .HandleAsync(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, _valoracion.Id, null, null), CancellationToken.None));

        Assert.Equal("Solo puedes acceder a las dietas en las que estás autorizado.", error.Message);
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task Consultar_IA_valoracion_inexistente_devuelve_404_antes_que_403()
    {
        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Handler()
            .HandleAsync(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, Guid.NewGuid(), null, null), CancellationToken.None));

        Assert.Equal("valoración", error.Recurso);
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task Consultar_IA_menu_de_la_valoracion_inexistente_devuelve_404_antes_que_403()
    {
        var huérfana = new ValoracionNutricional(
            Guid.NewGuid(), Guid.NewGuid(), _paciente.Id, Guid.NewGuid(), ResultadoNutricional.Buena.Id, FechaValoracion);
        _valoraciones.Valoraciones.Add(huérfana);

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Handler()
            .HandleAsync(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, huérfana.Id, null, null), CancellationToken.None));

        Assert.Equal("menú", error.Recurso);
        Assert.Equal(huérfana.MenuId, error.Id);
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task El_paciente_ve_la_explicacion_de_su_valoracion_sin_llamar_al_modelo()
    {
        var respuesta = await Explicacion(new IdentidadFalsa(RolesUsuario.Paciente, _paciente.Id), _valoracion.Id);

        Assert.False(respuesta.GeneradoPorIA);
        Assert.Equal(ResumenDeterminista, respuesta.Resumen);
        Assert.Equal(0, _asistente.Llamadas);
    }

    [Fact]
    public async Task Otro_paciente_no_ve_la_explicacion_y_el_personal_si()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Explicacion(new IdentidadFalsa(RolesUsuario.Paciente, Guid.NewGuid()), _valoracion.Id));

        Assert.False((await Explicacion(new IdentidadFalsa(RolesUsuario.Admin, null), _valoracion.Id)).GeneradoPorIA);
    }

    [Fact]
    public async Task La_explicacion_de_una_valoracion_que_no_existe_da_404()
        => await Assert.ThrowsAsync<NoEncontradoException>(
            () => Explicacion(new IdentidadFalsa(RolesUsuario.Nutricionista, Guid.NewGuid()), Guid.NewGuid()));

    [Fact]
    public async Task La_explicacion_determinista_se_guarda_y_se_reutiliza()
    {
        await Explicacion(new IdentidadFalsa(RolesUsuario.Paciente, _paciente.Id), _valoracion.Id);
        await Explicacion(new IdentidadFalsa(RolesUsuario.Paciente, _paciente.Id), _valoracion.Id);

        Assert.Single(_cache.Claves, c => c.Modo == ModoDeRespuesta.Determinista);
        Assert.Equal(1, _cache.Aciertos);
    }

    [Theory]
    [InlineData(TareaIA.GuionParaPaciente, "Hola", false)]
    [InlineData(TareaIA.ExplicarAnalisis, "Hola", true)]
    [InlineData((TareaIA)9, null, false)]
    public void El_validador_aplica_las_reglas_del_contrato(TareaIA tarea, string? pregunta, bool valido)
        => Assert.Equal(valido, new ConsultarIAValidator().Validate(new ConsultarIAQuery(tarea, Guid.NewGuid(), null, pregunta)).IsValid);

    [Fact]
    public void El_validador_rechaza_una_pregunta_larga_una_valoracion_vacia_y_una_fuente_vacia()
    {
        var validador = new ConsultarIAValidator();

        Assert.False(validador.Validate(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, Guid.NewGuid(), null, new string('a', 501))).IsValid);
        Assert.False(validador.Validate(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, Guid.Empty, null, null)).IsValid);
        Assert.False(validador.Validate(new ConsultarIAQuery(TareaIA.ExplicarAnalisis, Guid.NewGuid(), [""], null)).IsValid);
    }

    [Fact]
    public void AddIA_registra_el_orquestador_y_piezas_definitivas()
    {
        var servicios = new ServiceCollection().AddIA();

        Assert.Contains(servicios, s => s.ServiceType == typeof(ExplicadorIA));
        Assert.Contains(servicios, s => s.ServiceType == typeof(IConstructorDePrompt) && s.ImplementationType == typeof(ConstructorDePrompt));
        Assert.Contains(servicios, s => s.ServiceType == typeof(IAuditorDePrompt) && s.ImplementationType == typeof(AuditorDePrompt));
        Assert.Contains(servicios, s => s.ServiceType == typeof(IGeneradorDeterminista) && s.ImplementationType == typeof(GeneradorDeterminista));
        Assert.Contains(servicios, s => s.ServiceType == typeof(ICacheDeRespuestasIA) && s.ImplementationType == typeof(CacheDeRespuestasIA));
    }

    [Fact]
    public void AddIA_es_idempotente_y_resuelve_una_implementacion_por_interfaz_desde_el_contenedor()
    {
        var servicios = new ServiceCollection()
            .AddSingleton(Options.Create(new IAOptions()))
            .AddSingleton<ISalaRepository>(_salas)
            .AddIA()
            .AddIA();

        Assert.Equal(1, servicios.Count(s => s.ServiceType == typeof(IConstructorDePrompt)));
        Assert.Equal(1, servicios.Count(s => s.ServiceType == typeof(IAuditorDePrompt)));

        var proveedor = servicios.BuildServiceProvider();
        Assert.IsType<ConstructorDePrompt>(proveedor.GetService<IConstructorDePrompt>());
        Assert.IsType<AuditorDePrompt>(proveedor.GetService<IAuditorDePrompt>());
    }

    // ---- ayudas ----

    private ExplicadorIA Explicador() => new(
        _banco.PacientesRepo,
        _banco.DietasRepo,
        _salas,
        _proveedores.Values,
        new ConstructorDePrompt(Options.Create(new IAOptions())),
        new AuditorDePrompt(),
        new GeneradorDeterminista(),
        _cache,
        _asistente,
        _registros);

    private ConsultarIAHandler Handler(Guid? nutricionistaId = null)
        => new(_valoraciones, _banco.MenusRepo,
            new IdentidadFalsa(RolesUsuario.Nutricionista, nutricionistaId ?? _nutricionista.Id),
            _banco.NutricionistasRepo, Explicador());

    private Task<RespuestaIADto> Consultar(TareaIA tarea, IReadOnlyList<string>? bloques = null, string? pregunta = null)
        => Handler().HandleAsync(new ConsultarIAQuery(tarea, _valoracion.Id, bloques, pregunta), CancellationToken.None);

    private Task<RespuestaIADto> Explicacion(IIdentidadAutenticada identidad, Guid valoracionId)
        => new ObtenerExplicacionHandler(_valoraciones, identidad, Explicador())
            .HandleAsync(new ObtenerExplicacionQuery(valoracionId), CancellationToken.None);

    private static ResultadoDeContexto Bloque(string fuente, string resumen, params double[] cifras)
        => new(new BloqueDeContexto(fuente, 1, resumen, cifras.Select((c, i) => (c, i)).ToDictionary(x => $"{fuente}.{x.i}", x => x.c)), []);

    /// <summary>Un bloque con las claves de cifras de su proveedor, que son las que lee el generador determinista.</summary>
    private static ResultadoDeContexto Bloque(string fuente, string resumen, params (string Clave, double Valor)[] cifras)
        => new(new BloqueDeContexto(fuente, 1, resumen, cifras.ToDictionary(c => c.Clave, c => c.Valor)), []);

    private static ResultadoDeContexto BloqueDeValoracion(string resumen)
        => Bloque("valoracion", resumen, ("valoracion.valor", 4), ("valoracion.maximo", 5));

    /// <summary>Un proveedor que devuelve siempre el mismo resultado y guarda el caso que recibió.</summary>
    private sealed class ProveedorFijo(string fuente, ResultadoDeContexto? resultado) : IProveedorDeContexto
    {
        public string Fuente => fuente;

        public ResultadoDeContexto? Resultado { get; set; } = resultado;

        public int Llamadas { get; private set; }

        public ContextoDeCaso? UltimoCaso { get; private set; }

        public Task<ResultadoDeContexto?> ConstruirAsync(ContextoDeCaso caso, CancellationToken ct = default)
        {
            Llamadas++;
            UltimoCaso = caso;
            return Task.FromResult(Resultado);
        }
    }

    /// <summary>El modelo falso: devuelve un texto fijo o lanza.</summary>
    private sealed class AsistenteFalso : IAsistenteIA
    {
        public string Texto { get; set; } = string.Empty;

        public Exception? Error { get; set; }

        public int Llamadas { get; private set; }

        public PromptIA? UltimoPrompt { get; private set; }

        public Task<string> CompletarAsync(PromptIA prompt, CancellationToken ct = default)
        {
            Llamadas++;
            UltimoPrompt = prompt;
            return Error is null ? Task.FromResult(Texto) : Task.FromException<string>(Error);
        }
    }

    /// <summary>Una caché en memoria, que cuenta los aciertos.</summary>
    private sealed class CacheEnMemoria : ICacheDeRespuestasIA
    {
        private readonly Dictionary<(TareaIA, ModoDeRespuesta, string), RespuestaIADto> _guardadas = [];

        public IEnumerable<(TareaIA Tarea, ModoDeRespuesta Modo)> Claves => _guardadas.Keys.Select(k => (k.Item1, k.Item2));

        public int Aciertos { get; private set; }

        public Task<RespuestaIADto?> ObtenerAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, CancellationToken ct)
        {
            var encontrada = _guardadas.GetValueOrDefault((tarea, modo, entrada));
            if (encontrada is not null)
            {
                Aciertos++;
            }

            return Task.FromResult(encontrada);
        }

        public Task GuardarAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, RespuestaIADto respuesta, CancellationToken ct)
        {
            _guardadas[(tarea, modo, entrada)] = respuesta;
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Repositorio de salas en memoria para las pruebas del orquestador: devuelve la sala registrada para un id o
    /// null cuando no existe.
    /// </summary>
    private sealed class SalaRepositorioFalso : ISalaRepository
    {
        private readonly Dictionary<Guid, Sala> _salas = [];

        public Task<bool> ExisteNombreAsync(
            string nombre,
            Guid? excluirId = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_salas.Values.Any(s =>
                s.Id != excluirId && string.Equals(s.Nombre.Trim(), nombre.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<Sala?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_salas.GetValueOrDefault(id));

        public Task<IReadOnlyList<Sala>> ListAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Sala>>([.. _salas.Values]);

        public Task AddAsync(Sala entity, CancellationToken cancellationToken = default)
        {
            _salas[entity.Id] = entity;
            return Task.CompletedTask;
        }

        public void Remove(Sala entity) => _salas.Remove(entity.Id);

        public Sala Registrar(Guid id, string nombre)
        {
            var sala = new Sala(id, nombre);
            _salas[id] = sala;
            return sala;
        }
    }
}
