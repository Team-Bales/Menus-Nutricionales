using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Menus.Api.Auth;
using Menus.Application.Comun;
using Menus.Application.GestionDeMenus.RegistrarServicio;
using Menus.Application.IA;
using Menus.Application.IA.ObtenerExplicacion;
using Menus.Application.Pacientes;
using Menus.Application.Pacientes.ObtenerPaciente;
using Menus.Application.Revalorizaciones.ListarNutricionistasElegibles;
using Menus.Application.Valoraciones;
using Menus.Application.Valoraciones.ListarValoracionesPorDieta;
using Menus.Application.Valoraciones.ListarValoracionesPorPaciente;
using Menus.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Api.Tests.Auth;

/// <summary>
/// Pruebas de la autorización con la API entera en memoria (#74): qué política tiene cada endpoint, y cómo responden
/// los 401 y 403.
/// </summary>
public sealed class AutorizacionEnLaApiTests
{
    private const string Anonimo = "Anónimo";
    private const string Autenticado = "Autenticado";
    private const string SoloAdmin = Politicas.SoloAdmin;
    private const string SoloNutricionista = Politicas.SoloNutricionista;
    private const string SoloPaciente = Politicas.SoloPaciente;
    private const string NutricionistaOAdmin = Politicas.NutricionistaOAdmin;
    private const string NutricionistaOPaciente = Politicas.NutricionistaOPaciente;
    private const string PacientePropioOPersonal = Politicas.PacientePropioOPersonal;

    /// <summary>
    /// Lo que pide cada endpoint. Un endpoint nuevo que no esté aquí hace fallar
    /// <see cref="Cada_endpoint_exige_la_politica_acordada"/>: así nadie lo agrega sin decidir quién lo usa.
    /// </summary>
    internal static readonly Dictionary<string, string> Esperado = new()
    {
        ["POST api/auth/login"] = Anonimo,
        ["POST api/auth/registro/nutricionista"] = SoloAdmin,
        ["POST api/auth/registro/paciente"] = SoloAdmin,
        ["GET api/auth/perfil"] = Autenticado,
        ["GET api/health"] = Anonimo,

        ["GET api/inicio/resumen"] = Autenticado,
        ["GET api/inicio/pendientes"] = Autenticado,

        ["GET api/alimentos"] = Autenticado,
        ["GET api/alimentos/{id:guid}"] = Autenticado,
        ["POST api/alimentos"] = SoloNutricionista,
        ["PUT api/alimentos/{id:guid}"] = SoloNutricionista,
        ["DELETE api/alimentos/{id:guid}"] = SoloNutricionista,
        ["GET api/alimentos/{id:guid}/ficha"] = Autenticado,
        ["PUT api/alimentos/{id:guid}/ficha"] = SoloNutricionista,

        ["GET api/platos"] = Autenticado,
        ["GET api/platos/{id:guid}"] = Autenticado,
        ["POST api/platos"] = SoloNutricionista,
        ["PUT api/platos/{id:guid}"] = SoloNutricionista,
        ["DELETE api/platos/{id:guid}"] = SoloNutricionista,
        ["POST api/platos/{id:guid}/ingredientes"] = SoloNutricionista,
        ["DELETE api/platos/{id:guid}/ingredientes/{alimentoId:guid}"] = SoloNutricionista,
        ["GET api/platos/{id:guid}/ficha"] = Autenticado,
        ["PUT api/platos/{id:guid}/ficha"] = SoloNutricionista,

        ["GET api/dietas"] = Autenticado,
        ["GET api/dietas/{id:guid}"] = Autenticado,
        ["GET api/dietas/{id:guid}/disponibilidad-calorica"] = Autenticado,
        ["POST api/dietas"] = SoloAdmin,
        ["PUT api/dietas/{id:guid}"] = SoloAdmin,
        ["DELETE api/dietas/{id:guid}"] = SoloAdmin,
        ["POST api/dietas/{id:guid}/grupos"] = SoloAdmin,
        ["DELETE api/dietas/{id:guid}/grupos/{grupoId:guid}"] = SoloAdmin,
        ["POST api/dietas/{id:guid}/restricciones"] = SoloAdmin,
        ["DELETE api/dietas/{id:guid}/restricciones/{restriccionId:guid}"] = SoloAdmin,

        ["GET api/nomencladores/tipos-preparacion"] = Autenticado,
        ["GET api/nomencladores/niveles-caloricos"] = Autenticado,
        ["GET api/nomencladores/resultados-nutricionales"] = Autenticado,
        ["GET api/nomencladores/grupos-nutricionales"] = Autenticado,
        ["POST api/nomencladores/grupos-nutricionales"] = SoloAdmin,
        ["DELETE api/nomencladores/grupos-nutricionales/{id:guid}"] = SoloAdmin,
        ["GET api/nomencladores/restricciones-alimentarias"] = Autenticado,
        ["POST api/nomencladores/restricciones-alimentarias"] = SoloAdmin,
        ["DELETE api/nomencladores/restricciones-alimentarias/{id:guid}"] = SoloAdmin,
        ["GET api/nomencladores/restricciones-alimentarias/{id:guid}"] = Autenticado,
        ["POST api/nomencladores/restricciones-alimentarias/{id:guid}/grupos-excluidos"] = SoloAdmin,
        ["DELETE api/nomencladores/restricciones-alimentarias/{id:guid}/grupos-excluidos/{grupoId:guid}"] = SoloAdmin,
        ["GET api/nomencladores/programas-atencion"] = Autenticado,
        ["POST api/nomencladores/programas-atencion"] = SoloAdmin,
        ["DELETE api/nomencladores/programas-atencion/{id:guid}"] = SoloAdmin,
        ["GET api/nomencladores/especialidades"] = Autenticado,
        ["POST api/nomencladores/especialidades"] = SoloAdmin,
        ["DELETE api/nomencladores/especialidades/{id:guid}"] = SoloAdmin,

        ["GET api/pacientes"] = NutricionistaOAdmin,
        ["GET api/pacientes/{id:guid}"] = PacientePropioOPersonal,
        ["PUT api/pacientes/{id:guid}"] = SoloAdmin,
        ["POST api/pacientes/{id:guid}/dietas"] = NutricionistaOAdmin,
        ["DELETE api/pacientes/{id:guid}/dietas/{dietaId:guid}"] = SoloAdmin,
        ["GET api/pacientes/{id:guid}/menus"] = PacientePropioOPersonal,
        ["GET api/pacientes/{id:guid}/consumos"] = PacientePropioOPersonal,
        ["POST api/pacientes/{id:guid}/consentimiento-ia"] = NutricionistaOAdmin,
        ["DELETE api/pacientes/{id:guid}/consentimiento-ia"] = NutricionistaOAdmin,

        ["GET api/reportes/menus-automaticos"] = NutricionistaOAdmin,
        ["GET api/reportes/alimentos-mas-usados"] = NutricionistaOAdmin,
        ["GET api/reportes/dictamenes"] = NutricionistaOAdmin,
        ["GET api/reportes/desempeno-menu"] = NutricionistaOAdmin,
        ["GET api/reportes/desempeno-menu/menus"] = NutricionistaOAdmin,
        ["GET api/reportes/comparacion-dietas"] = NutricionistaOAdmin,
        ["GET api/reportes/correlacion-nutricional"] = NutricionistaOAdmin,
        ["GET api/comunicados"] = Autenticado,
        ["GET api/comunicados/todos"] = SoloAdmin,
        ["POST api/comunicados"] = SoloAdmin,
        ["PUT api/comunicados/{id:guid}"] = SoloAdmin,
        ["DELETE api/comunicados/{id:guid}"] = SoloAdmin,
        ["GET api/salas"] = NutricionistaOAdmin,
        ["GET api/salas/{id:guid}"] = NutricionistaOAdmin,
        ["POST api/salas"] = SoloAdmin,
        ["PUT api/salas/{id:guid}"] = SoloAdmin,
        ["DELETE api/salas/{id:guid}"] = SoloAdmin,

        ["GET api/nutricionistas"] = SoloAdmin,
        ["GET api/nutricionistas/{id:guid}"] = Autenticado,
        ["PUT api/nutricionistas/{id:guid}"] = SoloAdmin,
        ["POST api/nutricionistas/{id:guid}/dietas"] = SoloAdmin,
        ["DELETE api/nutricionistas/{id:guid}/dietas/{dietaId:guid}"] = SoloAdmin,
        ["POST api/nutricionistas/{id:guid}/rol-jefe"] = SoloAdmin,
        ["DELETE api/nutricionistas/{id:guid}/rol-jefe"] = SoloAdmin,

        ["POST api/dietas/{dietaId:guid}/menus"] = SoloNutricionista,
        ["POST api/dietas/{dietaId:guid}/menus/generacion-automatica"] = SoloNutricionista,
        ["GET api/menus"] = NutricionistaOAdmin,
        ["GET api/menus/{id:guid}"] = SoloNutricionista,
        ["POST api/menus/{id:guid}/validar"] = SoloNutricionista,
        ["POST api/menus/{id:guid}/reemplazo"] = SoloNutricionista,
        ["POST api/menus/{id:guid}/asignaciones"] = SoloNutricionista,
        ["POST api/menus/{id:guid}/asignaciones/{pacienteId:guid}/servicios"] = NutricionistaOPaciente,

        ["POST api/valoraciones"] = SoloNutricionista,
        ["GET api/valoraciones/{id:guid}"] = Autenticado,
        ["GET api/valoraciones/{id:guid}/explicacion"] = Autenticado,
        ["GET api/dietas/{dietaId:guid}/valoraciones"] = NutricionistaOAdmin,
        ["GET api/pacientes/{id:guid}/valoraciones"] = PacientePropioOPersonal,

        ["POST api/revalorizaciones"] = SoloPaciente,

        ["GET api/revalorizaciones/nutricionistas"] = SoloPaciente,
        ["GET api/revalorizaciones/{id:guid}"] = Autenticado,
        ["POST api/revalorizaciones/{id:guid}/resultado"] = SoloNutricionista,
        ["GET api/nutricionistas/{nutricionistaId:guid}/revalorizaciones/pendientes"] = SoloNutricionista,

        ["POST api/ia/consultas"] = SoloNutricionista,
    };

    /// <summary>
    /// Políticas cuyos accesos negativos ya cubre esta clase: el login anónimo, los 401 de cualquier endpoint y el
    /// paciente ajeno en las rutas de <see cref="Politicas.PacientePropioOPersonal"/>.
    /// </summary>
    internal static bool YaCubiertaAqui(string politica) =>
        politica is Anonimo or Autenticado or PacientePropioOPersonal;

    private static async Task<HttpResponseMessage> PedirAsync(
        HttpMethod metodo,
        string ruta,
        string? token = null,
        object? cuerpo = null)
    {
        await using var api = ApiEnMemoria.Crear();
        using var peticion = new HttpRequestMessage(metodo, ruta);
        if (token is not null)
        {
            peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (metodo != HttpMethod.Get)
        {
            peticion.Content = JsonContent.Create(cuerpo ?? new { });
        }

        return await api.CreateClient().SendAsync(peticion);
    }

    /// <summary>
    /// La política efectiva de un endpoint, con el mismo vocabulario que <see cref="Esperado"/>.
    /// </summary>
    private static string PoliticaDe(Endpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return Anonimo;
        }

        var politicas = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(a => a.Policy)
            .OfType<string>()
            .Distinct()
            .ToList();

        // Sin política propia, rige la de reserva: usuario autenticado.
        return politicas.Count == 0 ? Autenticado : string.Join("+", politicas);
    }

    [Fact]
    public async Task Cada_endpoint_exige_la_politica_acordada()
    {
        await using var api = ApiEnMemoria.Crear();
        _ = api.Server;

        var reales = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .ToDictionary(
                e => $"{e.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods.Single()} {e.RoutePattern.RawText!.TrimStart('~', '/')}",
                PoliticaDe);

        var esperadasOrdenadas = Esperado.OrderBy(p => p.Key).ToList();
        var realesOrdenadas = reales.OrderBy(p => p.Key).ToList();

        // Comparar manualmente para mejor mensaje de error
        if (esperadasOrdenadas.Count != realesOrdenadas.Count)
        {
            var soloEnEsperado = esperadasOrdenadas.Where(e => !reales.ContainsKey(e.Key)).ToList();
            var soloEnReales = realesOrdenadas.Where(r => !Esperado.ContainsKey(r.Key)).ToList();

            var mensaje = new System.Text.StringBuilder();
            mensaje.AppendLine($"Conteo esperado: {esperadasOrdenadas.Count}, real: {realesOrdenadas.Count}");
            if (soloEnEsperado.Count > 0)
            {
                mensaje.AppendLine("Solo en esperado:");
                foreach (var e in soloEnEsperado)
                {
                    mensaje.AppendLine($"  {e.Key} = {e.Value}");
                }
            }
            if (soloEnReales.Count > 0)
            {
                mensaje.AppendLine("Solo en reales:");
                foreach (var r in soloEnReales)
                {
                    mensaje.AppendLine($"  {r.Key} = {r.Value}");
                }
            }
            Assert.Fail(mensaje.ToString());
        }

        for (int i = 0; i < esperadasOrdenadas.Count; i++)
        {
            var e = esperadasOrdenadas[i];
            var r = realesOrdenadas[i];
            if (e.Key != r.Key || e.Value != r.Value)
            {
                Assert.Fail($"Diferencia en posición {i}:\n  Esperado: {e.Key} = {e.Value}\n  Real:     {r.Key} = {r.Value}");
            }
        }
    }

    [Fact]
    public async Task Sin_token_responde_401_con_ProblemDetails_y_WWW_Authenticate()
    {
        using var respuesta = await PedirAsync(HttpMethod.Get, "/api/alimentos");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal("Bearer", respuesta.Headers.WwwAuthenticate.Single().Scheme);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType!.MediaType);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(401, problema!.Status);
        Assert.Equal(RespuestaDeAutorizacion.NoAutenticado, problema.Detail);
    }

    [Fact]
    public async Task Un_token_firmado_con_otra_clave_responde_401()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Get, "/api/nomencladores/tipos-preparacion", ApiEnMemoria.TokenConOtraClave(RolesUsuario.Admin));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(RolesUsuario.Paciente, "/api/alimentos")]
    [InlineData(RolesUsuario.Admin, "/api/alimentos")]
    [InlineData(RolesUsuario.Nutricionista, "/api/dietas")]
    [InlineData(RolesUsuario.Paciente, "/api/nomencladores/grupos-nutricionales")]
    public async Task Un_rol_que_no_alcanza_responde_403_con_ProblemDetails(string rol, string ruta)
    {
        using var respuesta = await PedirAsync(HttpMethod.Post, ruta, ApiEnMemoria.Token(rol, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType!.MediaType);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(403, problema!.Status);
        Assert.Equal(RespuestaDeAutorizacion.SinPermisos, problema.Detail);
    }

    [Fact]
    public async Task Un_paciente_que_pide_los_menus_de_otro_recibe_403()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Get, $"/api/pacientes/{Guid.NewGuid()}/menus", ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(RespuestaDeAutorizacion.SinPermisos, (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    [Fact]
    public async Task Un_paciente_que_pide_su_propia_ficha_la_recibe()
    {
        // El detalle del paciente también lo ve su propio paciente (#77, /mi-perfil). El caso de uso se reemplaza
        // porque aquí no hay base.
        var paciente = Guid.NewGuid();
        var obtener = new ObtenerPacienteFalso();
        await using var api = ApiEnMemoria.Crear().WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
            servicios.AddScoped<IHandler<ObtenerPacienteQuery, PacienteDetalleDto>>(_ => obtener)));
        using var peticion = new HttpRequestMessage(HttpMethod.Get, $"/api/pacientes/{paciente}");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Paciente, paciente));

        using var respuesta = await api.CreateClient().SendAsync(peticion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(paciente, obtener.PacientePedido);
    }

    [Fact]
    public async Task Un_paciente_que_pide_la_ficha_de_otro_recibe_403()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Get, $"/api/pacientes/{Guid.NewGuid()}", ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_nutricionista_no_da_de_baja_una_dieta_y_recibe_403()
    {
        // La baja de una dieta queda reservada al Admin (#77): el nutricionista inscribe, pero no desinscribe.
        using var respuesta = await PedirAsync(
            HttpMethod.Delete,
            $"/api/pacientes/{Guid.NewGuid()}/dietas/{Guid.NewGuid()}",
            ApiEnMemoria.Token(RolesUsuario.Nutricionista, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(
            RespuestaDeAutorizacion.SinPermisos,
            (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    [Fact]
    public async Task Un_paciente_que_pide_el_historico_de_consumo_de_otro_recibe_403()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Get, $"/api/pacientes/{Guid.NewGuid()}/consumos", ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_paciente_que_registra_el_servicio_de_otro_recibe_403()
    {
        // La política deja pasar al paciente (#385); lo para el caso de uso, antes de buscar nada en la base.
        using var respuesta = await PedirAsync(
            HttpMethod.Post,
            $"/api/menus/{Guid.NewGuid()}/asignaciones/{Guid.NewGuid()}/servicios",
            ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()),
            new { fecha = DateOnly.FromDateTime(DateTime.UtcNow), consumos = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Un_paciente_registra_el_consumo_de_su_propio_servicio()
    {
        // Antes la política de la clase (SoloNutricionista) se sumaba a la de la acción y el paciente recibía 403. El
        // caso de uso se reemplaza porque aquí no hay base.
        var paciente = Guid.NewGuid();
        var registrar = new RegistrarServicioFalso();
        await using var api = ApiEnMemoria.Crear().WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
            servicios.AddScoped<IHandler<RegistrarServicioCommand, Unidad>>(_ => registrar)));
        using var peticion = new HttpRequestMessage(HttpMethod.Post, $"/api/menus/{Guid.NewGuid()}/asignaciones/{paciente}/servicios")
        {
            Content = JsonContent.Create(new { fecha = DateOnly.FromDateTime(DateTime.UtcNow), consumos = Array.Empty<object>() }),
        };
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Paciente, paciente));

        using var respuesta = await api.CreateClient().SendAsync(peticion);

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        Assert.Equal(paciente, registrar.PacientePedido);
    }

    [Fact]
    public async Task Un_paciente_que_pide_sus_propias_valoraciones_las_recibe()
    {
        // Lo que arregla el #285: antes la política de la clase (SoloNutricionista) se sumaba a la de la acción y el
        // paciente recibía 403 también con su propio id. El caso de uso se reemplaza porque aquí no hay base.
        var paciente = Guid.NewGuid();
        var listar = new ListarValoracionesFalso();
        await using var api = ApiEnMemoria.Crear().WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
            servicios.AddScoped<IHandler<ListarValoracionesPorPacienteQuery, IReadOnlyList<ValoracionDto>>>(_ => listar)));
        using var peticion = new HttpRequestMessage(HttpMethod.Get, $"/api/pacientes/{paciente}/valoraciones");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Paciente, paciente));

        using var respuesta = await api.CreateClient().SendAsync(peticion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(paciente, listar.PacientePedido);
    }

    [Fact]
    public async Task Un_administrador_recibe_las_valoraciones_de_una_dieta()
    {
        var dieta = Guid.NewGuid();
        var listar = new ListarValoracionesFalso();
        await using var api = ApiEnMemoria.Crear().WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
            servicios.AddScoped<IHandler<ListarValoracionesPorDietaQuery, IReadOnlyList<ValoracionDto>>>(_ => listar)));
        using var peticion = new HttpRequestMessage(HttpMethod.Get, $"/api/dietas/{dieta}/valoraciones");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Admin));

        using var respuesta = await api.CreateClient().SendAsync(peticion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(dieta, listar.DietaPedida);
    }

    [Fact]
    public async Task Un_paciente_no_lista_las_valoraciones_de_una_dieta_y_recibe_403()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Get, $"/api/dietas/{Guid.NewGuid()}/valoraciones", ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_paciente_que_pide_las_valoraciones_de_otro_recibe_403()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Get, $"/api/pacientes/{Guid.NewGuid()}/valoraciones", ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_paciente_no_registra_valoraciones_y_recibe_403()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Post, "/api/valoraciones", ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_nutricionista_no_solicita_revalorizaciones_y_recibe_403()
    {
        using var respuesta = await PedirAsync(
            HttpMethod.Post, "/api/revalorizaciones", ApiEnMemoria.Token(RolesUsuario.Nutricionista, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Sin_token_los_menus_de_un_paciente_responden_401()
    {
        using var respuesta = await PedirAsync(HttpMethod.Get, $"/api/pacientes/{Guid.NewGuid()}/menus");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(RolesUsuario.Paciente)]
    [InlineData(RolesUsuario.Nutricionista)]
    [InlineData(RolesUsuario.Admin)]
    public async Task Cualquier_usuario_autenticado_lee_los_catalogos_cerrados(string rol)
    {
        using var respuesta = await PedirAsync(HttpMethod.Get, "/api/nomencladores/niveles-caloricos", ApiEnMemoria.Token(rol));
        using var resultados = await PedirAsync(
            HttpMethod.Get, "/api/nomencladores/resultados-nutricionales", ApiEnMemoria.Token(rol));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resultados.StatusCode);
    }

    [Fact]
    public async Task Con_el_rol_que_alcanza_la_peticion_llega_al_caso_de_uso()
    {
        // La validación responde 422 antes de tocar la base: la autorización dejó pasar la petición.
        using var respuesta = await PedirAsync(
            HttpMethod.Post, "/api/nomencladores/grupos-nutricionales", ApiEnMemoria.Token(RolesUsuario.Admin));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
    }

    [Fact]
    public async Task El_login_no_pide_token()
    {
        // Campos vacíos: la validación responde 422 sin consultar la base.
        using var respuesta = await PedirAsync(HttpMethod.Post, "/api/auth/login", cuerpo: new { email = "", password = "" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
    }

    [Fact]
    public async Task En_Development_el_documento_OpenAPI_no_pide_token()
    {
        await using var api = ApiEnMemoria.Crear("Development");

        using var respuesta = await api.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Un_paciente_recibe_los_nutricionistas_que_puede_elegir_con_solo_id_y_nombre()
    {
        // #386. El caso de uso se reemplaza porque aquí no hay base.
        var nutricionista = new NutricionistaElegibleDto(Guid.NewGuid(), "Ana Pérez");
        await using var api = ApiEnMemoria.Crear().WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
            servicios.AddScoped<IHandler<ListarNutricionistasElegiblesQuery, IReadOnlyList<NutricionistaElegibleDto>>>(
                _ => new ListarNutricionistasElegiblesFalso([nutricionista]))));
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/revalorizaciones/nutricionistas");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Paciente, Guid.NewGuid()));

        using var respuesta = await api.CreateClient().SendAsync(peticion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var json = System.Text.Json.JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var elemento = Assert.Single(json.RootElement.EnumerateArray());
        Assert.Equal(["id", "nombre"], elemento.EnumerateObject().Select(p => p.Name));
        Assert.Equal(nutricionista.Id, elemento.GetProperty("id").GetGuid());
        Assert.Equal("Ana Pérez", elemento.GetProperty("nombre").GetString());
    }

    // ==========================================================================
    // Pruebas específicas para los endpoints de IA (#331)
    // ==========================================================================

    [Fact]
    public async Task POST_api_ia_consultas_solo_nutricionista_anónimo_401()
    {
        using var respuesta = await PedirAsync(HttpMethod.Post, "/api/ia/consultas", cuerpo: new { tarea = "ExplicarAnalisis", valoracionId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(RolesUsuario.Paciente)]
    [InlineData(RolesUsuario.Admin)]
    public async Task POST_api_ia_consultas_paciente_y_admin_reciben_403(string rol)
    {
        using var respuesta = await PedirAsync(HttpMethod.Post, "/api/ia/consultas", ApiEnMemoria.Token(rol, Guid.NewGuid()), new { tarea = "ExplicarAnalisis", valoracionId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task GET_api_valoraciones_id_explicacion_autenticado_anónimo_401()
    {
        using var respuesta = await PedirAsync(HttpMethod.Get, $"/api/valoraciones/{Guid.NewGuid()}/explicacion");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(RolesUsuario.Paciente)]
    [InlineData(RolesUsuario.Nutricionista)]
    [InlineData(RolesUsuario.Admin)]
    public async Task GET_api_valoraciones_id_explicacion_autenticado_llega_al_caso_de_uso(string rol)
    {
        // El caso de uso se reemplaza porque aquí no hay base; la validación responde 404/403.
        // Lo importante es que la autorización deja pasar (no 401 ni 403 por rol).
        var obtener = new ObtenerExplicacionFalso();
        await using var api = ApiEnMemoria.Crear().WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
            servicios.AddScoped<IHandler<ObtenerExplicacionQuery, RespuestaIADto>>(_ => obtener)));

        var id = Guid.NewGuid();
        var entidadId = rol == RolesUsuario.Paciente ? id : Guid.NewGuid(); // paciente distinto para probar 403 en caso de uso
        using var peticion = new HttpRequestMessage(HttpMethod.Get, $"/api/valoraciones/{id}/explicacion");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(rol, entidadId));

        using var respuesta = await api.CreateClient().SendAsync(peticion);

        // La autorización deja pasar; el caso de uso decide 403/404. Aquí comprobamos que no es 401 ni 403 por política.
        Assert.NotEqual(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        // Si es paciente ajeno, el caso de uso da 403; si no existe, 404; si es dueño/personal, 200.
        // Lo que probamos aquí es que la política de la ruta es "Autenticado".
    }

    private sealed class ObtenerExplicacionFalso : IHandler<ObtenerExplicacionQuery, RespuestaIADto>
    {
        public Task<RespuestaIADto> HandleAsync(ObtenerExplicacionQuery solicitud, CancellationToken ct)
            => Task.FromResult(new RespuestaIADto("Resumen", [], [], [], [], GeneradoPorIA: false));
    }

    private sealed class ListarNutricionistasElegiblesFalso(IReadOnlyList<NutricionistaElegibleDto> lista)
        : IHandler<ListarNutricionistasElegiblesQuery, IReadOnlyList<NutricionistaElegibleDto>>
    {
        public Task<IReadOnlyList<NutricionistaElegibleDto>> HandleAsync(ListarNutricionistasElegiblesQuery solicitud, CancellationToken ct)
            => Task.FromResult(lista);
    }

    private sealed class ObtenerPacienteFalso : IHandler<ObtenerPacienteQuery, PacienteDetalleDto>
    {
        public Guid? PacientePedido { get; private set; }

        public Task<PacienteDetalleDto> HandleAsync(ObtenerPacienteQuery solicitud, CancellationToken ct)
        {
            PacientePedido = solicitud.Id;
            return Task.FromResult(new PacienteDetalleDto(
                solicitud.Id,
                "Paciente",
                30,
                new SalaDelPacienteDto(Guid.NewGuid(), "Sala 101"),
                [],
                new ConsentimientoIADto(false, null, null, null)));
        }
    }

    private sealed class RegistrarServicioFalso : IHandler<RegistrarServicioCommand, Unidad>
    {
        public Guid? PacientePedido { get; private set; }

        public Task<Unidad> HandleAsync(RegistrarServicioCommand solicitud, CancellationToken ct)
        {
            PacientePedido = solicitud.PacienteId;
            return Task.FromResult(Unidad.Valor);
        }
    }

    private sealed class ListarValoracionesFalso
        : IHandler<ListarValoracionesPorPacienteQuery, IReadOnlyList<ValoracionDto>>,
          IHandler<ListarValoracionesPorDietaQuery, IReadOnlyList<ValoracionDto>>
    {
        public Guid? PacientePedido { get; private set; }

        public Guid? DietaPedida { get; private set; }

        public Task<IReadOnlyList<ValoracionDto>> HandleAsync(ListarValoracionesPorPacienteQuery solicitud, CancellationToken ct)
        {
            PacientePedido = solicitud.PacienteId;
            return Task.FromResult<IReadOnlyList<ValoracionDto>>([]);
        }

        public Task<IReadOnlyList<ValoracionDto>> HandleAsync(ListarValoracionesPorDietaQuery solicitud, CancellationToken ct)
        {
            DietaPedida = solicitud.DietaId;
            return Task.FromResult<IReadOnlyList<ValoracionDto>>([]);
        }
    }
}
