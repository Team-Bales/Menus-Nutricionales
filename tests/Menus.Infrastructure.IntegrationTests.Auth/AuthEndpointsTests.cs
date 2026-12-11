using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Menus.Api;
using Menus.Application.Auth;
using Menus.Application.Auth.RegistroNutricionista;
using Menus.Application.Auth.RegistroPaciente;
using Menus.Application.Comun;
using Menus.Domain;
using Menus.Domain.Abstractions.Security;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence;
using Menus.Infrastructure.Persistence.Repositories;
using Menus.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Auth;

/// <summary>
/// Pruebas de integración end-to-end para los endpoints de autenticación.
/// Usan Testcontainers para PostgreSQL y WebApplicationFactory para la API.
/// </summary>
[Collection("PostgreSQL")]
public sealed class AuthEndpointsTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;
    private readonly LoggerQueCaptura _capturador = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    // Configuración JWT de prueba (clave de 32+ bytes para HS256)
    private const string TestJwtKey = "clave-secreta-de-prueba-que-es-suficientemente-larga-para-hs256";
    private const string TestJwtIssuer = "Menus.Test";
    private const string TestJwtAudience = "menus-nutricionales-api";
    private const string TestJwtExpiresMinutes = "60";

    public AuthEndpointsTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ReiniciarAsync();

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                // Configurar JWT ANTES de que Program ejecute AddInfrastructure.
                // UseSetting establece valores en la configuración del host que WebApplication.CreateBuilder recoge.
                builder.UseSetting("Jwt:Key", TestJwtKey);
                builder.UseSetting("Jwt:Issuer", TestJwtIssuer);
                builder.UseSetting("Jwt:Audience", TestJwtAudience);
                builder.UseSetting("Jwt:ExpiresMinutes", TestJwtExpiresMinutes);
                // No configurar AuthBootstrap para que no interfiera

                builder.ConfigureTestServices(services =>
                {
                    // Capturar los logs de la API para comprobar que no filtran credenciales.
                    services.AddSingleton<ILoggerProvider>(_capturador);

                    // Sobrescribir la configuración de BD para usar la del fixture
                    var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<MenusDbContext>));
                    if (descriptor != null)
                    {
                        services.Remove(descriptor);
                    }

                    services.AddDbContext<MenusDbContext>(options =>
                        options.UseNpgsql(_fixture.CadenaDeConexion));
                });
            });

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static string GenerarTokenAdmin(Guid usuarioId, Guid? entidadId = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtClaimTypes.Subject, usuarioId.ToString()),
            new(JwtClaimTypes.Role, RolesUsuario.Admin),
        };
        if (entidadId.HasValue)
        {
            claims.Add(new Claim(JwtClaimTypes.EntidadId, entidadId.Value.ToString()));
        }
        var token = new JwtSecurityToken(
            issuer: TestJwtIssuer,
            audience: TestJwtAudience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string GenerarTokenNutricionista(Guid usuarioId, Guid entidadId)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtClaimTypes.Subject, usuarioId.ToString()),
            new(JwtClaimTypes.Role, RolesUsuario.Nutricionista),
            new(JwtClaimTypes.EntidadId, entidadId.ToString()),
        };
        var token = new JwtSecurityToken(
            issuer: TestJwtIssuer,
            audience: TestJwtAudience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string GenerarToken(
        string issuer,
        string audience,
        string key,
        IEnumerable<Claim> claims,
        DateTime notBefore,
        DateTime expires)
    {
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: notBefore,
            expires: expires,
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task AssertCredencialesInvalidasAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(StatusCodes.Status401Unauthorized, problem.Status);
        Assert.Equal("Unauthorized", problem.Title);
        Assert.Equal("Credenciales inválidas.", problem.Detail);
    }

    [Fact]
    public async Task Login_EmailInexistente_Devuelve401Indistinguible()
    {
        var request = new LoginCommand("noexiste@test.com", "password123");

        var response = await _client.PostAsJsonAsync("/api/auth/login", request);

        await AssertCredencialesInvalidasAsync(response);
    }

    [Fact]
    public async Task Login_PasswordIncorrecta_Devuelve401Indistinguible()
    {
        // Crear un usuario primero
        var usuarioId = Guid.NewGuid();
        var passwordHasher = new BCryptPasswordHasher();
        var passwordHash = passwordHasher.Hash("passwordCorrecto");

        await using (var ctx = _fixture.CrearContexto())
        {
            var usuario = Usuario.Crear(usuarioId, "test@test.com", passwordHash, RolesUsuario.Admin, null);
            ctx.Usuarios.Add(usuario);
            await ctx.SaveChangesAsync();
        }

        var request = new LoginCommand("test@test.com", "passwordIncorrecto");

        var response = await _client.PostAsJsonAsync("/api/auth/login", request);

        await AssertCredencialesInvalidasAsync(response);
    }

    [Fact]
    public async Task Login_CredencialesCorrectas_DevuelveTokenYRol()
    {
        var usuarioId = Guid.NewGuid();
        var passwordHasher = new BCryptPasswordHasher();
        var passwordHash = passwordHasher.Hash("password123");

        await using (var ctx = _fixture.CrearContexto())
        {
            var usuario = Usuario.Crear(usuarioId, "test@test.com", passwordHash, RolesUsuario.Admin, null);
            ctx.Usuarios.Add(usuario);
            await ctx.SaveChangesAsync();
        }

        var request = new LoginCommand("test@test.com", "password123");

        var response = await _client.PostAsJsonAsync("/api/auth/login", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<LoginResult>();
        Assert.NotNull(result);
        Assert.False(string.IsNullOrEmpty(result.Token));
        Assert.Equal(RolesUsuario.Admin, result.Rol);
        Assert.True(result.Expira > DateTime.UtcNow);
    }

    [Fact]
    public async Task Login_CredencialesInvalidas_NoEscribeLaPasswordEnLosLogs()
    {
        const string password = "passwordNoDebeAparecer123";
        var request = new LoginCommand("noexiste@test.com", password);

        var response = await _client.PostAsJsonAsync("/api/auth/login", request);

        await AssertCredencialesInvalidasAsync(response);
        Assert.DoesNotContain(password, Logs());
    }

    [Fact]
    public async Task Login_CredencialesCorrectas_NoEscribeLaPasswordNiElTokenEnLosLogs()
    {
        const string password = "passwordCorrectoNoAparece123";
        var usuarioId = Guid.NewGuid();
        var passwordHash = new BCryptPasswordHasher().Hash(password);

        await using (var ctx = _fixture.CrearContexto())
        {
            ctx.Usuarios.Add(Usuario.Crear(usuarioId, "login-seguro@test.com", passwordHash, RolesUsuario.Admin, null));
            await ctx.SaveChangesAsync();
        }

        var request = new LoginCommand("login-seguro@test.com", password);
        var response = await _client.PostAsJsonAsync("/api/auth/login", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<LoginResult>();
        Assert.NotNull(result);

        var logs = Logs();
        Assert.DoesNotContain(password, logs);
        Assert.DoesNotContain(result.Token, logs);
    }

    [Fact]
    public async Task Login_PasswordCorta_Devuelve422SinRepetirLaPassword()
    {
        const string passwordCorta = "s3cr3t";
        var request = new LoginCommand("login-corto@test.com", passwordCorta);

        var response = await _client.PostAsJsonAsync("/api/auth/login", request);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.DoesNotContain(passwordCorta, await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(passwordCorta, Logs());
    }

    [Fact]
    public async Task Perfil_ConToken_DevuelveLosDatosDelUsuario()
    {
        var usuarioId = Guid.NewGuid();
        var entidadId = Guid.NewGuid();
        var passwordHasher = new BCryptPasswordHasher();

        await using (var ctx = _fixture.CrearContexto())
        {
            var usuario = Usuario.Crear(
                usuarioId,
                "perfil@test.com",
                passwordHasher.Hash("password123"),
                RolesUsuario.Nutricionista,
                entidadId);
            ctx.Usuarios.Add(usuario);
            await ctx.SaveChangesAsync();
        }

        var token = GenerarTokenNutricionista(usuarioId, entidadId);
        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _client.GetAsync("/api/auth/perfil");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var perfil = await response.Content.ReadFromJsonAsync<PerfilDto>();
        Assert.NotNull(perfil);
        Assert.Equal("perfil@test.com", perfil.Email);
        Assert.Equal(RolesUsuario.Nutricionista, perfil.Rol);
        Assert.Equal(entidadId, perfil.EntidadId);

        _client.DefaultRequestHeaders.Authorization = null;
    }

    [Fact]
    public async Task Menus_UnNutricionistaSoloVeLosDeLasDietasEnLasQueEstaAutorizado()
    {
        // RF-07 (#410), de punta a punta: con la API, la base y el token reales. La misma petición da 200 en la dieta
        // autorizada y 403 en la otra, con ProblemDetails.
        var nutricionistaId = Guid.NewGuid();
        var autorizada = Guid.NewGuid();
        var ajena = Guid.NewGuid();
        await using (var ctx = _fixture.CrearContexto())
        {
            var programa = new ProgramaAtencion(Guid.NewGuid(), $"Programa RF-07 {Guid.NewGuid():N}");
            var especialidad = new Especialidad(Guid.NewGuid(), $"Especialidad RF-07 {Guid.NewGuid():N}");
            // Cada dieta tiene que exigir al menos un grupo nutricional (RK-07).
            var grupo = new GrupoNutricional(Guid.NewGuid(), $"Grupo RF-07 {Guid.NewGuid():N}");
            ctx.ProgramasAtencion.Add(programa);
            ctx.Especialidades.Add(especialidad);
            ctx.GruposNutricionales.Add(grupo);
            foreach (var (id, nombre) in new[] { (autorizada, "autorizada"), (ajena, "ajena") })
            {
                var dieta = new Dieta(id, $"Dieta {nombre} {id:N}", programa.Id);
                dieta.AgregarGrupo(grupo.Id, TipoCobertura.Requerido);
                ctx.Dietas.Add(dieta);
            }

            var nutricionista = new Nutricionista(nutricionistaId, "Nutricionista RF-07", especialidad.Id);
            nutricionista.AutorizarDieta(autorizada);
            ctx.Nutricionistas.Add(nutricionista);
            await ctx.SaveChangesAsync();
        }

        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", GenerarTokenNutricionista(Guid.NewGuid(), nutricionistaId));

        var deLaAutorizada = await _client.GetAsync($"/api/menus?dietaId={autorizada}");
        var deLaAjena = await _client.GetAsync($"/api/menus?dietaId={ajena}");

        Assert.Equal(HttpStatusCode.OK, deLaAutorizada.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deLaAjena.StatusCode);
        Assert.Equal("application/problem+json", deLaAjena.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task RegistroNutricionista_SinToken_Devuelve401()
    {
        var request = new RegistrarNutricionistaCommand("Dr. Nutri", "nutri@test.com", "password123", Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/auth/registro/nutricionista", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RegistroNutricionista_TokenNoAdmin_Devuelve403()
    {
        var usuarioId = Guid.NewGuid();
        var entidadId = Guid.NewGuid();
        var token = GenerarTokenNutricionista(usuarioId, entidadId);

        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var request = new RegistrarNutricionistaCommand("Dr. Nutri", "nutri@test.com", "password123", Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/auth/registro/nutricionista", request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        _client.DefaultRequestHeaders.Authorization = null;
    }

    [Fact]
    public async Task RegistroNutricionista_TokenAdmin_CreaYRetorna201()
    {
        // Crear especialidad primero
        var especialidadId = Guid.NewGuid();
        await using (var ctx = _fixture.CrearContexto())
        {
            var especialidad = new Especialidad(especialidadId, $"Especialidad Auth {especialidadId:N}");
            ctx.Especialidades.Add(especialidad);
            await ctx.SaveChangesAsync();
        }

        var adminId = Guid.NewGuid();
        var token = GenerarTokenAdmin(adminId);

        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var request = new RegistrarNutricionistaCommand("Dr. Nutri", "nutri@test.com", "password123", especialidadId);

        var response = await _client.PostAsJsonAsync("/api/auth/registro/nutricionista", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<IdCreadoDto>();
        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);

        // Verificar que se persistió en BD
        await using (var ctx = _fixture.CrearContexto())
        {
            var nutricionista = await ctx.Nutricionistas.FirstOrDefaultAsync(n => n.Id == result.Id);
            Assert.NotNull(nutricionista);
            Assert.Equal("Dr. Nutri", nutricionista.Nombre);
            Assert.Equal(especialidadId, nutricionista.EspecialidadId);

            var usuario = await ctx.Usuarios.FirstOrDefaultAsync(u => u.EntidadId == result.Id && u.Rol == RolesUsuario.Nutricionista);
            Assert.NotNull(usuario);
            Assert.Equal("nutri@test.com", usuario.Email);
        }

        _client.DefaultRequestHeaders.Authorization = null;
    }

    [Fact]
    public async Task RegistroPaciente_TokenAdmin_CreaYRetorna201()
    {
        // Crear sala primero
        var salaId = Guid.NewGuid();
        await using (var ctx = _fixture.CrearContexto())
        {
            var sala = new Sala(salaId, "Sala 1");
            ctx.Salas.Add(sala);
            await ctx.SaveChangesAsync();
        }

        var adminId = Guid.NewGuid();
        var token = GenerarTokenAdmin(adminId);

        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var request = new RegistrarPacienteCommand("Paciente Test", "paciente@test.com", "password123", 30, salaId);

        var response = await _client.PostAsJsonAsync("/api/auth/registro/paciente", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<IdCreadoDto>();
        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);

        // Verificar que se persistió en BD
        await using (var ctx = _fixture.CrearContexto())
        {
            var paciente = await ctx.Pacientes.FirstOrDefaultAsync(p => p.Id == result.Id);
            Assert.NotNull(paciente);
            Assert.Equal("Paciente Test", paciente.Nombre);
            Assert.Equal(30, paciente.Edad);
            Assert.Equal(salaId, paciente.SalaId);

            var usuario = await ctx.Usuarios.FirstOrDefaultAsync(u => u.EntidadId == result.Id && u.Rol == RolesUsuario.Paciente);
            Assert.NotNull(usuario);
            Assert.Equal("paciente@test.com", usuario.Email);
        }

        _client.DefaultRequestHeaders.Authorization = null;
    }

    [Fact]
    public async Task Perfil_ConTokenValido_Devuelve200()
    {
        var usuarioId = Guid.NewGuid();
        await using (var ctx = _fixture.CrearContexto())
        {
            var hash = new BCryptPasswordHasher().Hash("password123");
            ctx.Usuarios.Add(Usuario.Crear(usuarioId, "jwt-valido@test.com", hash, RolesUsuario.Admin, null));
            await ctx.SaveChangesAsync();
        }

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GenerarTokenAdmin(usuarioId));

        var response = await _client.GetAsync("/api/auth/perfil");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Perfil_ConTokenExpirado_Devuelve401()
    {
        var token = GenerarToken(
            TestJwtIssuer,
            TestJwtAudience,
            TestJwtKey,
            [new Claim(JwtClaimTypes.Subject, Guid.NewGuid().ToString()), new Claim(JwtClaimTypes.Role, RolesUsuario.Admin)],
            DateTime.UtcNow.AddMinutes(-10),
            DateTime.UtcNow.AddMinutes(-5));

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _client.GetAsync("/api/auth/perfil");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Perfil_ConFirmaInvalida_Devuelve401()
    {
        var token = GenerarToken(
            TestJwtIssuer,
            TestJwtAudience,
            "esta-no-es-la-clave-correcta-1234567890",
            [new Claim(JwtClaimTypes.Subject, Guid.NewGuid().ToString()), new Claim(JwtClaimTypes.Role, RolesUsuario.Admin)],
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(10));

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _client.GetAsync("/api/auth/perfil");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Perfil_SinClaimsObligatorios_Devuelve401()
    {
        var token = GenerarToken(
            TestJwtIssuer,
            TestJwtAudience,
            TestJwtKey,
            [new Claim("otro", "valor")],
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(10));

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _client.GetAsync("/api/auth/perfil");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BootstrapAdmin_Idempotente_PrimeraCreaSegundaNoDuplica()
    {
        // Este test verifica el comportamiento del AuthBootstrapService
        // Usamos una configuración efímera para el test
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AuthBootstrap:Email"] = "bootstrap@test.com",
                ["AuthBootstrap:Password"] = "bootstrap123",
                ["Jwt:Key"] = "clave-secreta-de-prueba-que-es-suficientemente-larga-para-hs256",
                ["Jwt:Issuer"] = "Menus.Test",
                ["Jwt:Audience"] = "menus-nutricionales-api",
                ["Jwt:ExpiresMinutes"] = "60",
            })
            .Build();

        await using var provider = CrearBootstrapServiceProvider(config);

        // scope1: primera ejecución del bootstrap
        using (var scope1 = provider.CreateScope())
        {
            var bootstrap1 = scope1.ServiceProvider.GetRequiredService<Menus.Api.Auth.AuthBootstrapService>();
            await bootstrap1.StartAsync(CancellationToken.None);
        }

        // scope2 NUEVO: leer Admin con contexto fresco
        Guid adminId1;
        using (var scope2 = provider.CreateScope())
        {
            var ctx = scope2.ServiceProvider.GetRequiredService<MenusDbContext>();
            var admin1 = await ctx.Usuarios.FirstOrDefaultAsync(u => u.Rol == RolesUsuario.Admin);
            Assert.NotNull(admin1);
            Assert.Equal("bootstrap@test.com", admin1.Email);
            adminId1 = admin1.Id;
        }

        // scope3 NUEVO: segunda ejecución del bootstrap
        using (var scope3 = provider.CreateScope())
        {
            var bootstrap2 = scope3.ServiceProvider.GetRequiredService<Menus.Api.Auth.AuthBootstrapService>();
            await bootstrap2.StartAsync(CancellationToken.None);
        }

        // scope4 NUEVO: verificar idempotencia con contexto fresco
        using (var scope4 = provider.CreateScope())
        {
            var ctx = scope4.ServiceProvider.GetRequiredService<MenusDbContext>();
            var adminCount = await ctx.Usuarios.CountAsync(u => u.Rol == RolesUsuario.Admin);
            Assert.Equal(1, adminCount);

            var admin2 = await ctx.Usuarios.FirstOrDefaultAsync(u => u.Rol == RolesUsuario.Admin);
            Assert.NotNull(admin2);
            Assert.Equal(adminId1, admin2.Id);
        }
    }

    private ServiceProvider CrearBootstrapServiceProvider(IConfiguration config)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddDbContext<MenusDbContext>(options => options.UseNpgsql(_fixture.CadenaDeConexion));
        services.AddScoped<Menus.Domain.Abstractions.Repositories.IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<Menus.Domain.Abstractions.IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<Menus.Api.Auth.AuthBootstrapService>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task ValoracionesDeDieta_autorizada_200_ajena_403_inexistente_404()
    {
        // Flujo real con base, API y token de nutricionista: GET /api/dietas/{id}/valoraciones.
        var nutricionistaId = Guid.NewGuid();
        var autorizada = Guid.NewGuid();
        var ajena = Guid.NewGuid();
        await using (var ctx = _fixture.CrearContexto())
        {
            var programa = new ProgramaAtencion(Guid.NewGuid(), $"Programa VF {Guid.NewGuid():N}");
            var especialidad = new Especialidad(Guid.NewGuid(), $"Especialidad VF {Guid.NewGuid():N}");
            var grupo = new GrupoNutricional(Guid.NewGuid(), $"Grupo VF {Guid.NewGuid():N}");
            ctx.ProgramasAtencion.Add(programa);
            ctx.Especialidades.Add(especialidad);
            ctx.GruposNutricionales.Add(grupo);
            foreach (var (id, nombre) in new[] { (autorizada, "autorizada"), (ajena, "ajena") })
            {
                var dieta = new Dieta(id, $"Dieta {nombre} {id:N}", programa.Id);
                dieta.AgregarGrupo(grupo.Id, TipoCobertura.Requerido);
                ctx.Dietas.Add(dieta);
            }
            var nutricionista = new Nutricionista(nutricionistaId, "Nutricionista VF", especialidad.Id);
            nutricionista.AutorizarDieta(autorizada);
            ctx.Nutricionistas.Add(nutricionista);
            await ctx.SaveChangesAsync();
        }

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerarTokenNutricionista(Guid.NewGuid(), nutricionistaId));

        var autorizadaResp = await _client.GetAsync($"/api/dietas/{autorizada}/valoraciones");
        var ajenaResp = await _client.GetAsync($"/api/dietas/{ajena}/valoraciones");
        var inexistenteResp = await _client.GetAsync($"/api/dietas/{Guid.NewGuid()}/valoraciones");

        Assert.Equal(HttpStatusCode.OK, autorizadaResp.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ajenaResp.StatusCode);
        Assert.Equal("application/problem+json", ajenaResp.Content.Headers.ContentType!.MediaType);
        // 404 antes que 403: la dieta no existe aunque el token no esté autorizado para ella.
        Assert.Equal(HttpStatusCode.NotFound, inexistenteResp.StatusCode);
        Assert.Equal("application/problem+json", inexistenteResp.Content.Headers.ContentType!.MediaType);

        _client.DefaultRequestHeaders.Authorization = null;
    }

    private string Logs() => string.Join(Environment.NewLine, _capturador.Mensajes);

    /// <summary>
    /// Captura los mensajes de log de la API, incluido el texto de la excepción cuando se le pasa como argumento,
    /// igual que hace un proveedor real. Así la comprobación de secretos no da falsos negativos.
    /// </summary>
    private sealed class LoggerQueCaptura : ILoggerProvider, ILogger
    {
        public List<string> Mensajes { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public bool IsEnabled(LogLevel logLevel) => true;

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => this;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Mensajes.Add(formatter(state, exception));
            if (exception is not null)
            {
                Mensajes.Add(exception.ToString() ?? string.Empty);
            }
        }

        public void Dispose() { }
    }
}
