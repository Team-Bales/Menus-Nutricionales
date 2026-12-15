using System.Net;
using System.Text.Json;
using Menus.Api.Actor;
using Menus.Api.Auth;
using Menus.Api.Cors;
using Menus.Api.Errores;
using Menus.Api.Health;
using Menus.Api.IA;
using Menus.Api.Seguridad;
using Menus.Application;
using Menus.Application.Comun;
using Menus.Application.IA;
using Menus.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using IPNetwork = System.Net.IPNetwork;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// La IA permanece deshabilitada por defecto. Si se habilita un proveedor externo, la aceptación explícita de los
// términos es obligatoria (#333); ValidateOnStart evita que la API llegue a atender peticiones en una configuración
// incompleta, y el error dice qué término falta. La sección la enlaza AddInfrastructure (#323): aquí solo se valida.
builder.Services.AddSingleton<IValidateOptions<IAOptions>, ValidacionDeTerminosIA>();
builder.Services.AddOptions<IAOptions>().ValidateOnStart();
builder.Services.AddHostedService<RegistroDeTerminosIAHostedService>();

// Capa de aplicación (ADR-010): controladores, errores como ProblemDetails y quién actúa.
// Sin el [Required] implícito de los tipos no anulables, un campo vacío o ausente llega a FluentValidation y
// responde 422 con el formato del ADR-010 (§3), en lugar de un 400 de MVC con otro formato.
// Sin conversor global de enums: viajan como enteros, el contrato que espera el cliente Blazor
// (JsonSerializerDefaults.Web, sin conversor de enums). Así TipoCobertura llega como "tipo":0/1 en las peticiones
// (POST api/dietas/{id}/grupos, Grupos[].Tipo al crear) y se devuelve numérico en las respuestas (GrupoCubiertoDto,
// DietaDto). Solo EstrategiaDeGeneracion rechaza los enteros fuera de rango (99 → 400), a través de su propio
// conversor en el tipo; ningún otro enum cambia de serialización.
builder.Services.AddControllers(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

// Entrada malformada (JSON roto, cuerpo JSON vacío, tipo incorrecto): 400 con un mensaje genérico. No se reutiliza el
// ProblemDetails de MVC porque detalla el error de enlace y el nombre del tipo, información que no hace falta
// exponer (§13.3, OWASP). La validación de negocio sigue siendo 422 (ADR-010, §3).
builder.Services.Configure<ApiBehaviorOptions>(opciones =>
{
    opciones.InvalidModelStateResponseFactory = contexto =>
    {
        // Se arma con ProblemDetailsFactory para que el 400 lleve title, type y traceId, como el resto de errores.
        var problema = contexto.HttpContext.RequestServices
            .GetRequiredService<ProblemDetailsFactory>()
            .CreateProblemDetails(
                contexto.HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "La solicitud no es válida.");

        // ContentResult y no ObjectResult: el [Produces("application/json")] de los controladores impondría
        // application/json, y el contrato de errores del ADR-010 (§4) es application/problem+json.
        return new ContentResult
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentType = "application/problem+json",
            Content = JsonSerializer.Serialize(problema, JsonSerializerOptions.Web),
        };
    };
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorDeExcepciones>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IActorActual, ActorDesdeToken>();
builder.Services.AddScoped<IIdentidadAutenticada, IdentidadAutenticada>();
builder.Services.AddHostedService<AuthBootstrapService>();
builder.Services.AddPoliticasDeAutorizacion();
builder.Services.AddCorsDelCliente(builder.Configuration);

// Health checks: PostgreSQL y migraciones EF son Unhealthy; MongoDB y Redis son Degraded.
builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres", failureStatus: HealthStatus.Unhealthy)
    .AddCheck<EfMigrationsHealthCheck>("ef-migrations", failureStatus: HealthStatus.Unhealthy)
    .AddCheck<MongoHealthCheck>("mongo", failureStatus: HealthStatus.Degraded)
    .AddCheck<RedisHealthCheck>("redis", failureStatus: HealthStatus.Degraded);

// Solo configura HstsOptions; la cabecera HSTS la emite el middleware de cabeceras de seguridad, no UseHsts.
builder.Services.AddHsts(opciones =>
{
    opciones.MaxAge = TimeSpan.FromDays(365);
    opciones.IncludeSubDomains = true;
    opciones.Preload = false;
});

// La API está detrás de nginx en Compose. Con estas cabeceras, el rate limiting ve la IP del cliente y HSTS el
// esquema original. Solo se aceptan proxies de las redes de Seguridad:RedesDeProxy, no de toda red privada: si la
// API se expone en una red privada sin nginx delante, cualquiera en esa red podría falsear X-Forwarded-For y
// saltarse el límite. Compose fija la subred de su red interna y la declara aquí.
var redesDeProxy = builder.Configuration.GetSection("Seguridad:RedesDeProxy").Get<string[]>()!;
var redesDeProxyValidas = new List<IPNetwork>(redesDeProxy.Length);
foreach (var red in redesDeProxy)
{
    if (!IPNetwork.TryParse(red, out var redValida))
    {
        throw new InvalidOperationException($"Seguridad:RedesDeProxy contiene una red no válida: {red}.");
    }

    redesDeProxyValidas.Add(redValida);
}

// Cuántos proxies hay entre el cliente y la API. Con solo nginx es 1; con Caddy delante de nginx (producción,
// ADR-023) la cadena llega como "cliente, Caddy" y hacen falta 2, o el límite de peticiones agruparía a todos los
// usuarios bajo la IP de Caddy. Caddy sobrescribe X-Forwarded-For que llegue de un cliente, así que subir el valor
// no permite falsear la IP.
var saltosDeProxy = builder.Configuration.GetValue("Seguridad:SaltosDeProxy", 1);
if (saltosDeProxy < 1)
{
    throw new InvalidOperationException("Seguridad:SaltosDeProxy debe ser al menos 1.");
}

builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    opciones.ForwardLimit = saltosDeProxy;

    // Si KnownIPNetworks y KnownProxies quedan vacías, el middleware acepta cabeceras reenviadas de cualquier
    // origen. Se deja siempre loopback y se añaden solo las redes configuradas, así que por defecto únicamente se
    // aceptan cabeceras del propio host.
    opciones.KnownIPNetworks.Clear();
    opciones.KnownProxies.Clear();
    opciones.KnownProxies.Add(IPAddress.Loopback);
    opciones.KnownProxies.Add(IPAddress.IPv6Loopback);

    foreach (var red in redesDeProxyValidas)
    {
        opciones.KnownIPNetworks.Add(red);
    }
});

builder.Services.AddOptions<OpcionesDeLimiteDePeticiones>()
    .Bind(builder.Configuration.GetSection(OpcionesDeLimiteDePeticiones.Seccion))
    .Validate(o => o.PermitLimit > 0, "RateLimiting:PermitLimit debe ser mayor que cero.")
    .Validate(o => o.WindowSeconds > 0, "RateLimiting:WindowSeconds debe ser mayor que cero.")
    .ValidateOnStart();
builder.Services.AddLimiteDePeticiones();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Primero las cabeceras reenviadas: HSTS y el límite de peticiones dependen del esquema y de la IP del cliente.
app.UseForwardedHeaders();

// Las cabeceras se registran en OnStarting para que también las lleven los errores de UseExceptionHandler.
app.UseCabecerasDeSeguridad();

// El navegador tiene que poder leer también los errores (404, 409, 422), y la comprobación previa (OPTIONS) no puede
// llegar a la redirección a HTTPS.
app.UseCors(CorsDelCliente.Politica);

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    // El documento OpenAPI de desarrollo no pide token: la política de reserva lo cerraría.
    app.MapOpenApi().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// Después de la autorización: una petición sin permiso no consume cupo del límite.
app.UseRateLimiter();

app.MapControllers();

app.Run();

/// <summary>
/// Punto de entrada público para permitir WebApplicationFactory en pruebas de integración.
/// </summary>
public partial class Program { }
