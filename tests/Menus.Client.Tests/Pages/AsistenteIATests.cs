using System.Net;
using Bunit;
using Menus.Client.Administracion;
using Menus.Client.AsistenteIA;
using Menus.Client.Services;
using Menus.Client.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using AsistenteIAPage = Menus.Client.Pages.AsistenteIA;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas de la pestaña de IA para nutricionistas (#332) y de la explicación de una valoración. Los falsos responden
/// de forma asíncrona, como la API, así que cada prueba espera lo que comprueba.
/// </summary>
public sealed class AsistenteIATests : BunitContext
{
    private static readonly Guid PacienteId = AdministracionApiFalsa.PacienteId;
    private static readonly Guid ValoracionReciente = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid ValoracionAnterior = Guid.Parse("11111111-2222-3333-4444-666666666666");

    private readonly AsistenteIAApiFalsa _api = new();
    private readonly AdministracionApiFalsa _administracion = new();

    public AsistenteIATests()
    {
        Services.AddSingleton<IAsistenteIAApi>(_api);
        Services.AddSingleton<IAdministracionApi>(_administracion);
        AddAuthorization().SetAuthorized("nutri@centro.test").SetRoles(RolesDeUsuario.Nutricionista);
    }

    // ---- elegir el caso ----

    [Fact]
    public void Lista_los_pacientes_y_al_elegir_uno_trae_sus_valoraciones_con_la_mas_reciente_elegida()
    {
        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#paciente-ia").TextContent));

        cut.Find("#paciente-ia").Change(PacienteId.ToString());

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#valoracion-ia option").Count));
        Assert.Equal(PacienteId, _api.PacientePedido);
        Assert.Contains("Buena (4/5)", cut.Find("#valoracion-ia").TextContent);
        Assert.Equal(ValoracionReciente.ToString(), cut.Find("#valoracion-ia").GetAttribute("value"));
    }

    [Fact]
    public void Un_paciente_sin_valoraciones_lo_dice()
    {
        _api.Valoraciones = [];
        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#paciente-ia").TextContent));

        cut.Find("#paciente-ia").Change(PacienteId.ToString());

        cut.WaitForAssertion(() => Assert.Contains("Este paciente no tiene valoraciones.", cut.Markup));
    }

    [Fact]
    public void Volver_a_elegir_ningun_paciente_borra_la_valoracion()
    {
        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#paciente-ia").TextContent));
        cut.Find("#paciente-ia").Change(PacienteId.ToString());
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#valoracion-ia option").Count));

        cut.Find("#paciente-ia").Change(Guid.Empty.ToString());

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("#valoracion-ia option")));
    }

    [Fact]
    public void La_valoracion_del_enlace_se_usa_sin_elegir_paciente()
    {
        var enlace = Guid.NewGuid();
        Services.GetRequiredService<NavigationManager>().NavigateTo($"asistente-ia?valoracionId={enlace}");

        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Se usa la valoración del enlace", cut.Markup));
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(enlace, _api.SolicitudRecibida?.ValoracionId));
    }

    [Fact]
    public void Sin_valoracion_elegida_avisa_y_no_consulta()
    {
        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#paciente-ia").TextContent));

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Elige el paciente y la valoración.", cut.Markup));
        Assert.Null(_api.SolicitudRecibida);
    }

    [Fact]
    public void Un_error_al_listar_los_pacientes_se_muestra()
    {
        _administracion.ErrorAlListarPacientes = new ApiException(HttpStatusCode.ServiceUnavailable, MensajesDeConexion.SinServidor);

        var cut = Render<AsistenteIAPage>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void Un_error_al_listar_las_valoraciones_se_muestra()
    {
        _api.ErrorAlListarValoraciones = new ApiException(HttpStatusCode.Forbidden, "No tienes acceso a este paciente.");
        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#paciente-ia").TextContent));

        cut.Find("#paciente-ia").Change(PacienteId.ToString());

        cut.WaitForAssertion(() => Assert.Contains("No tienes acceso a este paciente.", cut.Find("[role=alert]").TextContent));
    }

    // ---- la consulta ----

    [Fact]
    public void Muestra_las_fuentes_reales_con_las_de_la_explicacion_marcadas()
    {
        var cut = Render<AsistenteIAPage>();

        cut.WaitForAssertion(() => Assert.Equal(FuenteDeContexto.Todas.Count, cut.FindAll(".ia-context-option").Count));
        Assert.True(cut.Find("input[value='valoracion']").HasAttribute("checked"));
        Assert.True(cut.Find("input[value='aceptacion']").HasAttribute("checked"));
        Assert.False(cut.Find("input[value='ficha']").HasAttribute("checked"));
        Assert.Contains("Correlación y revalorizaciones", cut.Markup);
        Assert.Equal("500", cut.Find("#pregunta-ia").GetAttribute("maxlength"));
    }

    [Fact]
    public void Consulta_con_la_valoracion_elegida_y_muestra_la_respuesta_con_el_aviso_fijo()
    {
        var cut = ConValoracionElegida();
        cut.Find("#pregunta-ia").Change("  ¿Qué debo revisar?  ");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Resumen de prueba", cut.Markup));
        var solicitud = _api.SolicitudRecibida!;
        Assert.Equal(ValoracionReciente, solicitud.ValoracionId);
        Assert.Equal(TareaDeIA.ExplicarAnalisis, solicitud.Tarea);
        Assert.Equal(["valoracion", "aceptacion"], solicitud.Bloques);
        Assert.Equal("¿Qué debo revisar?", solicitud.Pregunta);
        Assert.Contains("generado con asistencia de IA, revisado por el nutricionista", cut.Markup);
        Assert.Contains("Advertencia de prueba", cut.Markup);
        Assert.Contains("Valoración", cut.Find(".ia-sources").TextContent);
    }

    [Fact]
    public void Sugerir_marca_tambien_la_ficha_y_las_fuentes_se_envian_en_su_orden()
    {
        var cut = ConValoracionElegida();
        cut.Find("#tarea-ia").Change(TareaDeIA.SugerirAcciones.ToString());
        cut.WaitForAssertion(() => Assert.True(cut.Find("input[value='ficha']").HasAttribute("checked")));
        cut.Find("input[value='reporte-4']").Change(true);
        cut.Find("input[value='aceptacion']").Change(false);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotNull(_api.SolicitudRecibida));
        Assert.Equal(["valoracion", "ficha", "reporte-4"], _api.SolicitudRecibida!.Bloques);
    }

    [Fact]
    public void Sin_fuentes_marcadas_se_envia_la_lista_vacia_para_usar_las_de_la_tarea()
    {
        var cut = ConValoracionElegida();
        cut.Find("input[value='valoracion']").Change(false);
        cut.Find("input[value='aceptacion']").Change(false);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotNull(_api.SolicitudRecibida));
        Assert.Empty(_api.SolicitudRecibida!.Bloques);
    }

    [Fact]
    public void El_guion_borra_y_deshabilita_la_pregunta()
    {
        var cut = ConValoracionElegida();
        cut.Find("#pregunta-ia").Change("¿Qué explico?");

        cut.Find("#tarea-ia").Change(TareaDeIA.GuionParaPaciente.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.NotNull(_api.SolicitudRecibida));
        Assert.Null(_api.SolicitudRecibida!.Pregunta);
        Assert.True(cut.Find("#pregunta-ia").HasAttribute("disabled"));
        Assert.Contains("El guion para paciente no admite pregunta.", cut.Markup);
    }

    [Fact]
    public void Una_respuesta_determinista_no_lleva_el_aviso_de_IA()
    {
        _api.Respuesta = _api.Respuesta with { GeneradoPorIA = false, Secciones = [], Recomendaciones = [], Advertencias = [] };
        var cut = ConValoracionElegida();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Explicación automática", cut.Markup));
        Assert.DoesNotContain("generado con asistencia de IA", cut.Markup);
    }

    [Fact]
    public void Si_la_IA_no_esta_disponible_muestra_el_mensaje_de_la_API()
    {
        _api.Error = new ApiException(HttpStatusCode.ServiceUnavailable, "La IA no está disponible ahora.");
        var cut = ConValoracionElegida();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("La IA no está disponible ahora.", cut.Find("[role=alert]").TextContent));
        Assert.Contains("Aún no hay una consulta", cut.Markup);
    }

    // ---- la explicación de la valoración ----

    [Fact]
    public void La_explicacion_muestra_la_respuesta_determinista_de_la_valoracion()
    {
        var cut = Render<ExplicacionDeValoracion>(p => p.Add(c => c.ValoracionId, ValoracionReciente));

        cut.WaitForAssertion(() => Assert.Contains("Explicación de prueba.", cut.Markup));
        Assert.Equal(ValoracionReciente, _api.ValoracionExplicada);
        Assert.Contains("Explicación automática", cut.Markup);
        Assert.DoesNotContain("generado con asistencia de IA", cut.Markup);
    }

    [Fact]
    public void La_explicacion_de_una_valoracion_ajena_muestra_el_403_de_la_API()
    {
        _api.ErrorAlExplicar = new ApiException(HttpStatusCode.Forbidden, "Solo el paciente valorado y el personal ven esta explicación.");

        var cut = Render<ExplicacionDeValoracion>(p => p.Add(c => c.ValoracionId, ValoracionReciente));

        cut.WaitForAssertion(() => Assert.Contains("Solo el paciente valorado", cut.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void La_pagina_de_la_explicacion_usa_la_valoracion_de_la_ruta()
    {
        var cut = Render<Menus.Client.Pages.ExplicacionDeLaValoracion>(p => p.Add(c => c.Id, ValoracionAnterior));

        cut.WaitForAssertion(() => Assert.Equal(ValoracionAnterior, _api.ValoracionExplicada));
        Assert.Contains("Explicación de la valoración", cut.Markup);
    }

    [Fact]
    public void La_pagina_de_la_explicacion_ofrece_al_paciente_volver_a_su_atencion_fuera_del_pdf()
    {
        AddAuthorization().SetAuthorized("paciente@centro.test").SetRoles(RolesDeUsuario.Paciente);

        var cut = Render<Menus.Client.Pages.ExplicacionDeLaValoracion>(p => p.Add(c => c.Id, ValoracionAnterior));

        cut.WaitForAssertion(() => Assert.Contains("Explicación de prueba.", cut.Markup));
        var volver = Assert.Single(cut.FindAll("a[href='mi-atencion']"));
        Assert.Equal("Volver a mi atención", volver.TextContent.Trim());
        Assert.Contains("no-print", volver.ClassList);
    }

    [Fact]
    public void La_pagina_de_la_explicacion_no_ofrece_al_personal_volver_a_la_atencion_del_paciente()
    {
        var cut = Render<Menus.Client.Pages.ExplicacionDeLaValoracion>(p => p.Add(c => c.Id, ValoracionAnterior));

        cut.WaitForAssertion(() => Assert.Contains("Explicación de prueba.", cut.Markup));
        Assert.Empty(cut.FindAll("a[href='mi-atencion']"));
        Assert.DoesNotContain("Volver a mi atención", cut.Markup);
    }

    [Fact]
    public void Sin_pacientes_solo_queda_la_opcion_de_elegir()
    {
        _administracion.Pacientes = [];

        var cut = Render<AsistenteIAPage>();

        cut.WaitForAssertion(() => Assert.Equal(1, _administracion.UltimaConsultaPacientes?.Page));
        Assert.Single(cut.FindAll("#paciente-ia option"));
    }

    [Fact]
    public void Un_valor_de_paciente_que_no_es_un_id_cuenta_como_ninguno()
    {
        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#paciente-ia").TextContent));

        cut.Find("#paciente-ia").Change("no-es-un-id");

        cut.WaitForAssertion(() => Assert.Contains("Primero elige un paciente", cut.Find("#valoracion-ia").TextContent));
        Assert.Null(_api.PacientePedido);
    }

    [Fact]
    public void La_explicacion_solo_se_vuelve_a_pedir_si_cambia_la_valoracion()
    {
        var cut = Render<ExplicacionDeValoracion>(p => p.Add(c => c.ValoracionId, ValoracionReciente));
        cut.WaitForAssertion(() => Assert.Contains("Explicación de prueba.", cut.Markup));

        cut.Render(p => p.Add(c => c.ValoracionId, ValoracionReciente));
        Assert.Equal(1, _api.Explicaciones);

        cut.Render(p => p.Add(c => c.ValoracionId, ValoracionAnterior));
        cut.WaitForAssertion(() => Assert.Equal(2, _api.Explicaciones));
        Assert.Equal(ValoracionAnterior, _api.ValoracionExplicada);
    }

    [Fact]
    public void La_respuesta_sin_fuentes_no_muestra_la_seccion_y_una_fuente_desconocida_sale_con_su_clave()
    {
        var sinFuentes = Render<RespuestaDeIAVista>(p => p.Add(c => c.Respuesta, new RespuestaDeIA("R", [], [], [], [], false)));
        var desconocida = Render<RespuestaDeIAVista>(p => p.Add(c => c.Respuesta, new RespuestaDeIA("R", [], [], [], ["reporte-99"], false)));

        Assert.Empty(sinFuentes.FindAll(".ia-sources"));
        Assert.Contains("reporte-99", desconocida.Find(".ia-sources").TextContent);
    }

    private IRenderedComponent<AsistenteIAPage> ConValoracionElegida()
    {
        var cut = Render<AsistenteIAPage>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#paciente-ia").TextContent));
        cut.Find("#paciente-ia").Change(PacienteId.ToString());
        cut.WaitForAssertion(() => Assert.Equal(ValoracionReciente.ToString(), cut.Find("#valoracion-ia").GetAttribute("value")));
        return cut;
    }

    /// <summary>La API de IA falsa: responde de forma asíncrona y guarda lo que se le pidió.</summary>
    private sealed class AsistenteIAApiFalsa : IAsistenteIAApi
    {
        public SolicitudDeIA? SolicitudRecibida { get; private set; }

        public Guid? PacientePedido { get; private set; }

        public Guid? ValoracionExplicada { get; private set; }

        public int Explicaciones { get; private set; }

        public ApiException? Error { get; set; }

        public ApiException? ErrorAlListarValoraciones { get; set; }

        public ApiException? ErrorAlExplicar { get; set; }

        public IReadOnlyList<ValoracionDelPaciente> Valoraciones { get; set; } =
        [
            new(ValoracionReciente, Guid.NewGuid(), new ResultadoDeValoracion(Guid.NewGuid(), "Buena", 4), new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc)),
            new(ValoracionAnterior, Guid.NewGuid(), new ResultadoDeValoracion(Guid.NewGuid(), "Mala", 2), new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc)),
        ];

        public RespuestaDeIA Respuesta { get; set; } = new(
            "Resumen de prueba",
            [new SeccionDeIA("Hallazgo", "Texto de prueba")],
            ["Recomendación de prueba"],
            ["Advertencia de prueba"],
            ["valoracion", "aceptacion"],
            true);

        public async Task<RespuestaDeIA> ConsultarAsync(SolicitudDeIA solicitud, CancellationToken ct = default)
        {
            await Task.Yield();
            SolicitudRecibida = solicitud;
            return Error is null ? Respuesta : throw Error;
        }

        public async Task<IReadOnlyList<ValoracionDelPaciente>> ListarValoracionesAsync(Guid pacienteId, CancellationToken ct = default)
        {
            await Task.Yield();
            PacientePedido = pacienteId;
            return ErrorAlListarValoraciones is null ? Valoraciones : throw ErrorAlListarValoraciones;
        }

        public async Task<RespuestaDeIA> ExplicarAsync(Guid valoracionId, CancellationToken ct = default)
        {
            await Task.Yield();
            ValoracionExplicada = valoracionId;
            Explicaciones++;
            return ErrorAlExplicar is null
                ? new RespuestaDeIA("Explicación de prueba.", [], [], [], ["valoracion"], false)
                : throw ErrorAlExplicar;
        }
    }
}
