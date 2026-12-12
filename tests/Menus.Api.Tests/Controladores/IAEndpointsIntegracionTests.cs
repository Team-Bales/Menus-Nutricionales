using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading;
using Menus.Api.Auth;
using Menus.Application.Comun;
using Menus.Application.IA;
using Menus.Application.IA.ConsultarIA;
using Menus.Application.Valoraciones.ObtenerValoracion;
using Menus.Domain;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Api.Tests.Controladores;

/// <summary>
/// Pruebas de integración HTTP de los endpoints de IA (#331) con <see cref="WebApplicationFactory"/>.
/// Mantiene los handlers reales de Application y sustituye únicamente sus bordes por dobles en memoria:
/// repositorios/contexto mínimos y un <see cref="IAsistenteIA"/> falso que cuenta llamadas y lanza
/// <see cref="AsistenteIANoDisponibleException"/> con un texto centinela sensible.
/// No sustituye <see cref="IHandler{TQuery,TResult}"/> en estas pruebas conductuales.
/// </summary>
public sealed class IAEndpointsIntegracionTests
{
    private const string CentinelaIANoDisponible = "IA-CAIDA-PARA-PRUEBA";
    private const string MensajeNoDisponible = "La IA no está disponible ahora. Inténtalo de nuevo más tarde.";

    private static readonly Guid NutricionistaIdIA = Guid.Parse("11111111-1111-1111-1111-111111111001");
    private static readonly Guid DietaIdIA = Guid.Parse("11111111-1111-1111-1111-111111111002");

    private readonly WebApplicationFactory<Program> _factory;

    public IAEndpointsIntegracionTests()
    {
        // La configuración JWT y el entorno salen de ApiEnMemoria, como en el resto de las pruebas de la API: así un
        // cambio en lo que exige JWT (p. ej. Jwt:Audience, #373) no rompe solo esta clase (#443).
        _factory = ApiEnMemoria.Crear()
            .WithWebHostBuilder(builder =>
            {
                builder
                    .ConfigureTestServices(servicios =>
                    {
                        // Repositorios mínimos en memoria
                        servicios.AddScoped<IValoracionRepository, ValoracionRepositoryFalso>();
                        servicios.AddScoped<IPacienteRepository, PacienteRepositoryFalso>();
                        servicios.AddScoped<ISalaRepository, SalaRepositoryFalso>();
                        servicios.AddScoped<IDietaRepository, DietaRepositoryFalso>();
                        servicios.AddScoped<IMenuRepository, MenuRepositoryFalso>();
                        servicios.AddScoped<IConteoDePacientesPorDieta, ConteoDePacientesPorDietaFalso>();

                        // IAsistenteIA falso que cuenta llamadas y lanza excepción centinela
                        servicios.AddScoped<IAsistenteIA, AsistenteIAFalso>();
                        // Nutricionista autorizado para la dieta del menú de prueba (RF-07)
                        servicios.AddScoped<INutricionistaRepository>(_ => new NutricionistaRepositoryFalso());
                    });
            });
    }

    // ==========================================================================
    // POST /api/ia/consultas
    // ==========================================================================

    [Fact]
    public async Task POST_ExplicarAnalisis_con_IA_caida_responde_200_determinista_y_generadoPorIA_false()
    {
        var valoracionId = Guid.NewGuid();
        ConfigurarValoracionYpaciente(valoracionId);
        var cliente = ClienteConToken(RolesUsuario.Nutricionista, NutricionistaIdIA);

        var respuesta = await cliente.PostAsJsonAsync("/api/ia/consultas", new
        {
            tarea = "ExplicarAnalisis",
            valoracionId,
            bloques = new[] { "valoracion", "aceptacion" },
            pregunta = "¿Por qué?"
        });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var dto = await respuesta.Content.ReadFromJsonAsync<RespuestaIADto>();
        Assert.NotNull(dto);
        Assert.False(dto!.GeneradoPorIA);
        Assert.NotNull(dto.Secciones);
        Assert.NotNull(dto.Recomendaciones);
        Assert.NotNull(dto.Advertencias);
        Assert.NotNull(dto.FuentesUsadas);
        Assert.Contains(dto.Advertencias, a => a.Contains("La IA no estuvo disponible", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task POST_SugerirAcciones_con_IA_caida_responde_503_mensaje_generico_sin_centinela()
    {
        var valoracionId = Guid.NewGuid();
        ConfigurarValoracionYpaciente(valoracionId);
        var cliente = ClienteConToken(RolesUsuario.Nutricionista, NutricionistaIdIA);

        var respuesta = await cliente.PostAsJsonAsync("/api/ia/consultas", new
        {
            tarea = "SugerirAcciones",
            valoracionId,
            bloques = new[] { "valoracion", "aceptacion", "ficha" },
            pregunta = "¿Qué hacer?"
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType!.MediaType);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(503, problema!.Status);
        Assert.Equal(MensajeNoDisponible, problema.Detail);
        Assert.DoesNotContain(CentinelaIANoDisponible, problema.Detail ?? string.Empty);
    }

    [Fact]
    public async Task POST_GuionParaPaciente_con_IA_caida_responde_503_mensaje_generico_sin_centinela()
    {
        var valoracionId = Guid.NewGuid();
        ConfigurarValoracionYpaciente(valoracionId);
        var cliente = ClienteConToken(RolesUsuario.Nutricionista, NutricionistaIdIA);

        var respuesta = await cliente.PostAsJsonAsync("/api/ia/consultas", new
        {
            tarea = "GuionParaPaciente",
            valoracionId,
            bloques = new[] { "valoracion", "aceptacion" }
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType!.MediaType);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(503, problema!.Status);
        Assert.Equal(MensajeNoDisponible, problema.Detail);
        Assert.DoesNotContain(CentinelaIANoDisponible, problema.Detail ?? string.Empty);
    }

    [Theory]
    [InlineData("explicaranalisis")] // distinta capitalización
    [InlineData("Explicar Analisis")] // con espacio
    [InlineData("OtraTarea")]
    [InlineData("")]
    [InlineData(null)]
    public async Task POST_tarea_desconocida_o_ausente_responde_422(string? tarea)
    {
        var valoracionId = Guid.NewGuid();
        ConfigurarValoracionYpaciente(valoracionId);
        var cliente = ClienteConToken(RolesUsuario.Nutricionista);

        var respuesta = await cliente.PostAsJsonAsync("/api/ia/consultas", new
        {
            tarea,
            valoracionId,
            bloques = new[] { "valoracion" }
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType!.MediaType);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(422, problema!.Status);
    }

    [Fact]
    public async Task POST_valoracion_inexistente_responde_404()
    {
        var cliente = ClienteConToken(RolesUsuario.Nutricionista);
        var inexistente = Guid.NewGuid();
        // No configuramos la valoración, así que debe dar 404

        var respuesta = await cliente.PostAsJsonAsync("/api/ia/consultas", new
        {
            tarea = "ExplicarAnalisis",
            valoracionId = inexistente,
            bloques = new[] { "valoracion" }
        });

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    // ==========================================================================
    // GET /api/valoraciones/{id}/explicacion - solo autorización
    // ==========================================================================

    [Theory]
    [InlineData(RolesUsuario.Paciente)]
    [InlineData(RolesUsuario.Nutricionista)]
    [InlineData(RolesUsuario.Admin)]
    public async Task GET_explicacion_autenticado_llega_al_caso_de_uso(string rol)
    {
        var valoracionId = Guid.NewGuid();
        var entidadId = rol == RolesUsuario.Paciente ? valoracionId : Guid.NewGuid();
        ConfigurarValoracionYpaciente(valoracionId, entidadId);
        var cliente = ClienteConToken(rol, entidadId);

        var respuesta = await cliente.GetAsync($"/api/valoraciones/{valoracionId}/explicacion");

        // La autorización deja pasar (no 401 ni 403 por política).
        // El caso de uso puede devolver 404 (no existe) o 403 (paciente ajeno), pero no 401/403 por rol.
        Assert.NotEqual(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        if (rol != RolesUsuario.Paciente)
        {
            // Para personal, no debería ser 403 por política
            Assert.NotEqual(HttpStatusCode.Forbidden, respuesta.StatusCode);
        }
    }

    [Fact]
    public async Task GET_explicacion_paciente_ajeno_responde_403()
    {
        var valoracionId = Guid.NewGuid();
        var pacienteDueño = Guid.NewGuid();
        var pacienteAjeno = Guid.NewGuid();
        ConfigurarValoracionYpaciente(valoracionId, pacienteDueño);
        var cliente = ClienteConToken(RolesUsuario.Paciente, pacienteAjeno);

        var respuesta = await cliente.GetAsync($"/api/valoraciones/{valoracionId}/explicacion");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task GET_explicacion_sin_token_responde_401()
    {
        var cliente = _factory.CreateClient(); // sin token

        var respuesta = await cliente.GetAsync($"/api/valoraciones/{Guid.NewGuid()}/explicacion");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ==========================================================================
    // 401 y roles críticos para POST /api/ia/consultas
    // ==========================================================================

    [Fact]
    public async Task POST_sin_token_responde_401()
    {
        var cliente = _factory.CreateClient(); // sin token

        var respuesta = await cliente.PostAsJsonAsync("/api/ia/consultas", new
        {
            tarea = "ExplicarAnalisis",
            valoracionId = Guid.NewGuid(),
            bloques = new[] { "valoracion" }
        });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(RolesUsuario.Paciente)]
    [InlineData(RolesUsuario.Admin)]
    public async Task POST_con_Paciente_o_Admin_responde_403(string rol)
    {
        var cliente = ClienteConToken(rol);

        var respuesta = await cliente.PostAsJsonAsync("/api/ia/consultas", new
        {
            tarea = "ExplicarAnalisis",
            valoracionId = Guid.NewGuid(),
            bloques = new[] { "valoracion" }
        });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    // ==========================================================================
    // Helpers
    // ==========================================================================

    private void ConfigurarValoracionYpaciente(Guid valoracionId, Guid? pacienteId = null)
    {
        var pid = pacienteId ?? Guid.NewGuid();
        var menuId = Guid.NewGuid();
        var nutricionistaId = Guid.NewGuid();
        var resultadoId = Guid.Parse("138dec6d-8202-4b54-831c-e6fd21508695");
        var fecha = DateTime.UtcNow;

        // Crear dieta mínima (id fijo, autorizada para el nutricionista del token)
        var dietaId = DietaIdIA;
        var programaAtencionId = Guid.Parse("138dec6d-8202-4b54-831c-e6fd21508695");
        var dieta = new Dieta(dietaId, "Test Dieta", programaAtencionId);

        // Crear menú mínimo usando IDs válidos del catálogo de tipos de preparación
        var menu = new Menu(
            menuId,
            dietaId,
            nutricionistaId,
            fecha,
            10, // cantidadTotalAlimentos
            false, // esAutomatico
            new[]
            {
                (TipoPreparacion.Entrante.Id, 0.5m),
                (TipoPreparacion.PlatoFuerte.Id, 0.5m)
            }, // distribucion
            new[] { Guid.NewGuid() } // gruposNutricionalesIds
        );

        ValoracionRepositoryFalso.ValoracionDePrueba = new ValoracionNutricional(valoracionId, menuId, pid, nutricionistaId, resultadoId, fecha);
        PacienteRepositoryFalso.PacienteDePrueba = new Paciente(pid, "Paciente", 30, Guid.NewGuid());
        MenuRepositoryFalso.MenuDePrueba = menu;
        DietaRepositoryFalso.DietaDePrueba = dieta;
    }

    private HttpClient ClienteConToken(string rol, Guid? entidadId = null)
    {
        var cliente = _factory.CreateClient();
        var token = Token(rol, entidadId);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    private static string Token(string rol, Guid? entidadId = null) => ApiEnMemoria.Token(rol, entidadId);

    // ==========================================================================
    // Dobles en memoria
    // ==========================================================================

    /// <summary>Nutricionista en memoria autorizado para la dieta de las pruebas de IA caída.</summary>
    private sealed class NutricionistaRepositoryFalso : INutricionistaRepository
    {
        public Task<Nutricionista?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            if (id != NutricionistaIdIA)
            {
                return Task.FromResult<Nutricionista?>(null);
            }
            var nutricionista = new Nutricionista(NutricionistaIdIA, "Nutricionista IA", Guid.NewGuid());
            nutricionista.AutorizarDieta(DietaIdIA);
            return Task.FromResult<Nutricionista?>(nutricionista);
        }

        public Task<IReadOnlyList<Nutricionista>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Nutricionista>>(Array.Empty<Nutricionista>());

        public Task AddAsync(Nutricionista entity, CancellationToken ct = default) => Task.CompletedTask;

        public void Remove(Nutricionista entity) { }

        public Task<IReadOnlyList<Nutricionista>> GetByDietaAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Nutricionista>>(Array.Empty<Nutricionista>());

        public Task<(IReadOnlyList<Nutricionista> Nutricionistas, int Total)> BuscarAsync(
            Guid? especialidadId, int pagina, int tamano, CancellationToken ct = default)
            => Task.FromResult<(IReadOnlyList<Nutricionista> Nutricionistas, int Total)>((Array.Empty<Nutricionista>(), 0));
    }

    /// <summary>
    /// <see cref="IAsistenteIA"/> falso que cuenta llamadas y siempre lanza <see cref="AsistenteIANoDisponibleException"/>
    /// con un texto centinela para verificar que no se filtra en la respuesta.
    /// </summary>
    private sealed class AsistenteIAFalso : IAsistenteIA
    {
        private static int _contadorLlamadas;

        public static int ContadorLlamadas => _contadorLlamadas;

        public Task<string> CompletarAsync(PromptIA prompt, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _contadorLlamadas);
            throw new AsistenteIANoDisponibleException(CentinelaIANoDisponible);
        }
    }

    /// <summary>Repositorio de valoraciones en memoria para la prueba.</summary>
    private sealed class ValoracionRepositoryFalso : IValoracionRepository
    {
        public static ValoracionNutricional? ValoracionDePrueba { get; set; }

        public Task<ValoracionNutricional?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(ValoracionDePrueba?.Id == id ? ValoracionDePrueba : null);

        public Task<IReadOnlyList<ValoracionNutricional>> GetByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ValoracionNutricional>>(
                ValoracionDePrueba is not null && ids.Contains(ValoracionDePrueba.Id)
                    ? [ValoracionDePrueba]
                    : []);

        public Task<IReadOnlyList<ValoracionNutricional>> GetByPacienteAsync(Guid pacienteId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ValoracionNutricional>>(
                ValoracionDePrueba is not null && ValoracionDePrueba.PacienteId == pacienteId
                    ? [ValoracionDePrueba]
                    : []);

        public Task<IReadOnlyList<ValoracionNutricional>> GetByDietaAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ValoracionNutricional>>([]);

        public Task<IReadOnlyList<ValoracionNutricional>> GetByPacienteYDietaAsync(Guid pacienteId, Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ValoracionNutricional>>([]);

        public Task AddAsync(ValoracionNutricional entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(ValoracionNutricional entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<ValoracionNutricional>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ValoracionNutricional>>(
                ValoracionDePrueba is not null ? [ValoracionDePrueba] : []);

        public void Remove(ValoracionNutricional entity) { }
    }

    /// <summary>Repositorio de pacientes en memoria para la prueba.</summary>
    private sealed class PacienteRepositoryFalso : IPacienteRepository
    {
        public static Paciente? PacienteDePrueba { get; set; }

        public Task<Paciente?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(PacienteDePrueba?.Id == id ? PacienteDePrueba : null);

        public Task<IReadOnlyList<Paciente>> GetByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Paciente>>(
                PacienteDePrueba is not null && ids.Contains(PacienteDePrueba.Id)
                    ? [PacienteDePrueba]
                    : []);

        public Task<IReadOnlyList<Paciente>> GetBySalaAsync(Guid salaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Paciente>>([]);

        public Task<IReadOnlyList<Paciente>> GetByDietaAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Paciente>>([]);

        public Task<(IReadOnlyList<Paciente> Pacientes, int Total)> BuscarAsync(
            Guid? salaId, Guid? dietaId, int pagina, int tamano, CancellationToken ct = default)
            => Task.FromResult<(IReadOnlyList<Paciente>, int)>((Array.Empty<Paciente>(), 0));

        public Task AddAsync(Paciente entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(Paciente entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<Paciente>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Paciente>>(
                PacienteDePrueba is not null ? [PacienteDePrueba] : []);

        public void Remove(Paciente entity) { }
    }

    /// <summary>Repositorio de salas en memoria para la prueba: devuelve la sala del paciente de prueba.</summary>
    private sealed class SalaRepositoryFalso : ISalaRepository
    {
        public Task<bool> ExisteNombreAsync(string nombre, Guid? excluirId = null, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<Sala?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            var paciente = PacienteRepositoryFalso.PacienteDePrueba;
            return Task.FromResult<Sala?>(
                paciente is not null && paciente.SalaId == id ? new Sala(id, "Sala 3B") : null);
        }

        public Task<IReadOnlyList<Sala>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Sala>>([]);

        public Task AddAsync(Sala entity, CancellationToken ct = default) => Task.CompletedTask;

        public void Remove(Sala entity) { }
    }

    /// <summary>Repositorio de dietas en memoria para la prueba (mínimo).</summary>
    private sealed class DietaRepositoryFalso : IDietaRepository
    {
        public static Dieta? DietaDePrueba { get; set; }

        public Task<Dieta?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult<Dieta?>(DietaDePrueba);

        public Task<Dieta?> GetConGruposYRestriccionesAsync(Guid id, CancellationToken ct = default) => Task.FromResult<Dieta?>(DietaDePrueba);

        public Task<IReadOnlyList<Dieta>> GetByProgramaAtencionAsync(Guid programaAtencionId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Dieta>>([]);

        public Task<(IReadOnlyList<Dieta> Dietas, int Total)> BuscarAsync(
            Guid? programaAtencionId, int pagina, int tamano, CancellationToken ct = default)
            => Task.FromResult<(IReadOnlyList<Dieta>, int)>((Array.Empty<Dieta>(), 0));

        public Task<IReadOnlyDictionary<Guid, ConteosDeDieta>> ContarRelacionesAsync(
            IReadOnlyCollection<Guid> dietaIds, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, ConteosDeDieta>>(new Dictionary<Guid, ConteosDeDieta>());

        public Task<IReadOnlyList<Dieta>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Dieta>>([]);

        public Task<IReadOnlyList<Guid>> GetGruposProhibidosAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<string>> ListarNombresQueExigenGrupoConRestriccionAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<string>>([]);

        public Task AddAsync(Dieta entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(Dieta entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<Dieta>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Dieta>>(DietaDePrueba is not null ? [DietaDePrueba] : []);

        public void Remove(Dieta entity) { }
    }

    /// <summary>Repositorio de menús en memoria para la prueba (mínimo).</summary>
    private sealed class MenuRepositoryFalso : IMenuRepository
    {
        public static Menu? MenuDePrueba { get; set; }

        public Task<Menu?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult<Menu?>(MenuDePrueba);

        public Task<IReadOnlyList<Menu>> GetByDietaAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Menu>>(MenuDePrueba is not null ? [MenuDePrueba] : []);

        public Task<(IReadOnlyList<Menu> Menus, int Total)> BuscarAsync(
            Guid dietaId, EstadoDeMenu? estado, int pagina, int tamano, CancellationToken ct = default)
            => Task.FromResult<(IReadOnlyList<Menu>, int)>((Array.Empty<Menu>(), 0));

        public Task<IReadOnlyList<Menu>> GetByNutricionistaCreadorAsync(Guid nutricionistaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Menu>>([]);

        public Task<IReadOnlyList<Menu>> GetByPacienteAsync(Guid pacienteId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Menu>>([]);

        public Task<IReadOnlyList<Menu>> GetFinalesByDietaAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Menu>>(MenuDePrueba is not null ? [MenuDePrueba] : []);

        public Task<IReadOnlyList<Menu>> GetPendientesByDietaAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Menu>>([]);

        public Task<IReadOnlyDictionary<Guid, int>> ContarItemsFinalesPorNivelCaloricoAsync(Guid dietaId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, int>>(new Dictionary<Guid, int>());

        public Task AddAsync(Menu entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(Menu entidad, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<Menu>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Menu>>(MenuDePrueba is not null ? [MenuDePrueba] : []);

        public void Remove(Menu entity) { }
    }

    /// <summary>Conteo de pacientes por dieta en memoria para la prueba (mínimo).</summary>
    private sealed class ConteoDePacientesPorDietaFalso : IConteoDePacientesPorDieta
    {
        public Task<int> ContarAsync(string nombreDieta, int edadMinima, int? edadMaxima, CancellationToken ct)
            => Task.FromResult(10); // Devuelve un conteo mayor que KMinimo (5) para evitar advertencias de privacidad
    }
}
