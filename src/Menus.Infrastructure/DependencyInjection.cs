using System;
using System.Net;
using System.Threading.Tasks;
using Menus.Application.Catalogo;
using Menus.Application.Catalogo.Fichas;
using Menus.Application.Comun;
using Menus.Application.IA;
using Menus.Application.Inicio;
using Menus.Application.Reportes;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Abstractions.Security;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Menus.Infrastructure.Cache;
using Menus.Infrastructure.IA;
using Menus.Infrastructure.Mongo;
using Menus.Infrastructure.Persistence;
using Menus.Infrastructure.Persistence.Consultas;
using Menus.Infrastructure.Persistence.Repositories;
using Menus.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using StackExchange.Redis;

namespace Menus.Infrastructure;

/// <summary>Registro de los servicios de la capa de infraestructura en el contenedor de la API.</summary>
public static class DependencyInjection
{
    /// <summary>Registra la persistencia, los repositorios y la autenticación JWT.</summary>
    /// <param name="services">Contenedor de servicios.</param>
    /// <param name="configuration">Configuración de la aplicación.</param>
    /// <returns>El mismo contenedor, para encadenar registros.</returns>
    /// <exception cref="InvalidOperationException">
    /// Si la configuración JWT no es utilizable (clave ausente o demasiado corta, emisor vacío o
    /// vigencia no positiva); la clave se toma de variables de entorno o de user secrets. También si la IA
    /// está habilitada con una configuración no utilizable (<c>IA:Model</c> vacío, <c>IA:BaseUrl</c> que no
    /// es http o https, o <c>IA:TimeoutSegundos</c> no positivo).
    /// </exception>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<MenusDbContext>(opt =>
            opt.UseNpgsql(configuration.GetConnectionString("Postgres")));

        services.AddScoped<INutricionistaRepository, NutricionistaRepository>();
        services.AddScoped<IPacienteRepository, PacienteRepository>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IComunicadoRepository, ComunicadoRepository>();
        services.AddScoped<ISalaRepository, SalaRepository>();
        services.AddScoped<IRepository<Sala, Guid>, SalaRepository>();
        services.AddScoped<IMenuRepository, MenuRepository>();
        services.AddScoped<IValoracionRepository, ValoracionRepository>();
        services.AddScoped<IRevalorizacionRepository, RevalorizacionRepository>();
        services.AddScoped<IItemAlimentarioRepository, ItemAlimentarioRepository>();
        services.AddScoped<IAlimentoRepository, AlimentoRepository>();
        services.AddScoped<IPlatoRepository, PlatoRepository>();
        services.AddScoped<IDietaRepository, DietaRepository>();
        services.AddScoped<INomencladorRepository<GrupoNutricional>, GrupoNutricionalRepository>();
        services.AddScoped<RestriccionAlimentariaRepository>();
        services.AddScoped<IRestriccionAlimentariaRepository>(sp => sp.GetRequiredService<RestriccionAlimentariaRepository>());
        services.AddScoped<INomencladorRepository<RestriccionAlimentaria>>(sp => sp.GetRequiredService<RestriccionAlimentariaRepository>());
        services.AddScoped<INomencladorRepository<ProgramaAtencion>, ProgramaAtencionRepository>();
        services.AddScoped<INomencladorRepository<Especialidad>, EspecialidadRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Seguridad: hash de contraseñas y emisión de tokens
        services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<ITokenEmitter, JwtTokenService>();
        // Puerto de consultas informacionales (reportes)
        services.AddScoped<IConsultasInformacionales, LectorDeConsultasInformacionales>();
        // Conteo para la regla de combinaciones raras de los proveedores de contexto de IA (#325).
        services.AddScoped<IConteoDePacientesPorDieta, ConteoDePacientesPorDieta>();
        services.AddScoped<IConsultaDePendientesDeAdmin, ConsultaDePendientesDeAdmin>();

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        JwtBearerConfiguration.Validate(jwtOptions);

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.AddScoped<JwtTokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = JwtBearerConfiguration.CreateTokenValidationParameters(jwtOptions);
                options.Events = JwtBearerConfiguration.CreateJwtBearerEvents();
            });
        services.AddAuthorization();

        // MongoDB (ficha nutricional, ADR-005), solo si hay cadena de conexión: sin ella, la API arranca como antes.
        // La colección no se inicializa aquí; MenusMongoContext.InicializarAsync lo hace quien aloje el proceso.
        var cadenaMongo = configuration.GetConnectionString("Mongo");
        if (!string.IsNullOrWhiteSpace(cadenaMongo))
        {
            var url = MongoUrl.Create(cadenaMongo);
            services.AddSingleton<IMongoClient>(_ => new MongoClient(url));
            services.AddSingleton(sp => new MenusMongoContext(
                sp.GetRequiredService<IMongoClient>(),
                url.DatabaseName ?? throw new InvalidOperationException(
                    "La cadena de conexión de MongoDB (ConnectionStrings:Mongo) no indica la base de datos.")));

            // Ping de salud para el endpoint /api/health.
            services.AddSingleton<IMongoPing>(sp => new MongoPing(sp.GetRequiredService<IMongoClient>()));

            // Baja coordinada de alimentos y platos (RM-09): solo tiene sentido si hay ficha que borrar.
            services.AddScoped<IFichaNutricionalStore, FichaNutricionalStore>();

            // Lo que los casos de uso del catálogo mantienen de la ficha, después de confirmar (RM-09, R8-06).
            services.AddScoped<IDesgloseDeIngredientes, FichaNutricionalStore>();
            services.AddScoped<IFichasNutricionales, FichasNutricionalesEnMongo>();

            // Leer y escribir la ficha (#283), y dejar la colección con su validador e índice al arrancar.
            services.AddScoped<IAlmacenDeFichas, AlmacenDeFichasEnMongo>();
            services.AddHostedService<InicializacionDeFichasHostedService>();

            // Conciliación RM-10: opciones, conciliador y servicio hospedado.
            services.Configure<ConciliacionOptions>(configuration.GetSection(ConciliacionOptions.SectionName));
            services.AddScoped<IFichasConciliador, FichasConciliador>();

            var conciliacionOptions = configuration.GetSection(ConciliacionOptions.SectionName).Get<ConciliacionOptions>() ?? new ConciliacionOptions();
            if (conciliacionOptions.Habilitada)
            {
                services.AddHostedService<ConciliacionHostedService>();
            }
        }
        else
        {
            // Sin MongoDB no hay fichas: los casos de uso siguen funcionando, sin nada que mantener.
            services.AddScoped<IFichasNutricionales, SinFichasNutricionales>();
            // Y la ficha no se puede leer ni escribir: 503 (#283).
            services.AddSingleton<IAlmacenDeFichas, SinAlmacenDeFichas>();
            // Ping nulo: sin Mongo el health check de Mongo reporta Degraded sin fallar al resolver.
            services.AddSingleton<IMongoPing, NullMongoPing>();
        }

        // Redis (caché de disponibilidad calórica y valoraciones recientes, ADR-005), solo si hay cadena de
        // conexión: sin ella, las dos consultas se calculan siempre contra PostgreSQL (CacheNula).
        var cadenaRedis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(cadenaRedis))
        {
            var opcionesRedis = ConfigurationOptions.Parse(cadenaRedis);
            opcionesRedis.AbortOnConnectFail = false;
            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(opcionesRedis));
            services.AddSingleton<ICache, RedisCache>();

            // Ping de salud para el endpoint /api/health.
            services.AddSingleton<IRedisPing>(sp => new RedisPing(sp.GetRequiredService<IConnectionMultiplexer>()));
        }
        else
        {
            services.AddSingleton<ICache, CacheNula>();
            // Ping nulo: sin Redis el health check de Redis reporta Degraded sin fallar al resolver.
            services.AddSingleton<IRedisPing, NullRedisPing>();
        }

        // IA (#323): adaptador OpenAI-compatible y feature flag. Con Habilitada=false no se crea ningún cliente
        // HTTP: se registra una implementación que solo informa de que la IA no está disponible.
        var seccionIA = configuration.GetSection(IAOptions.SectionName);
        services.Configure<IAOptions>(seccionIA);
        var ia = new IAOptions();
        seccionIA.Bind(ia);
        if (ia.Habilitada)
        {
            if (string.IsNullOrWhiteSpace(ia.Model))
            {
                throw new InvalidOperationException(
                    "La integración de IA está habilitada pero el modelo (IA:Model) está vacío.");
            }

            if (!Uri.TryCreate(ia.BaseUrl, UriKind.Absolute, out var baseUrl)
                || (baseUrl.Scheme != Uri.UriSchemeHttp && baseUrl.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException(
                    "La URL base de la IA (IA:BaseUrl) debe ser una URL absoluta http o https.");
            }

            if (ia.TimeoutSegundos <= 0)
            {
                throw new InvalidOperationException(
                    "El tiempo de espera de la IA (IA:TimeoutSegundos) debe ser mayor que cero.");
            }

            // La barra final conserva /v1 al resolver la ruta relativa «chat/completions».
            var baseConBarra = AsistenteIAOpenAICompatible.BaseConBarra(baseUrl);
            services.AddHttpClient<IAsistenteIA, AsistenteIAOpenAICompatible>((_, cliente) =>
            {
                cliente.BaseAddress = baseConBarra;
                cliente.Timeout = TimeSpan.FromSeconds(ia.TimeoutSegundos);
            });
        }
        else
        {
            services.AddSingleton<IAsistenteIA, AsistenteIADeshabilitado>();
        }

        return services;
    }
}
