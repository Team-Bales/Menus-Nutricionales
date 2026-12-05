using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Menus.Api.Seguridad;
using Menus.Application.IA;
using Menus.Infrastructure.Mongo;
using Menus.Infrastructure.Security;
using Microsoft.Extensions.Configuration.UserSecrets;

namespace Menus.Api.Tests.Configuracion;

/// <summary>Ningún secreto se versiona y toda la configuración está documentada (#295).</summary>
public sealed partial class SecretosYConfiguracionTests
{
    private static readonly string Raiz = BuscarRaiz();

    [GeneratedRegex("password|secret|apikey|token$|(^|__)key$", RegexOptions.IgnoreCase)]
    private static partial Regex NombreDeSecreto();

    [Fact]
    public void La_api_admite_user_secrets()
        => Assert.NotNull(typeof(Program).Assembly.GetCustomAttribute<UserSecretsIdAttribute>());

    [Fact]
    public void Los_appsettings_versionados_no_traen_secretos()
    {
        var ficheros = Directory.GetDirectories(Path.Combine(Raiz, "src"))
            .SelectMany(proyecto => new[] { proyecto, Path.Combine(proyecto, "wwwroot") })
            .Where(Directory.Exists)
            .SelectMany(carpeta => Directory.GetFiles(carpeta, "appsettings*.json"))
            .ToList();

        Assert.NotEmpty(ficheros);
        Assert.Empty(ficheros.SelectMany(fichero =>
        {
            using var json = JsonDocument.Parse(File.ReadAllText(fichero));
            return Secretos(json.RootElement, string.Empty).Select(clave => $"{Path.GetFileName(fichero)}: {clave}").ToList();
        }));
    }

    [Fact]
    public void El_env_de_ejemplo_solo_trae_marcadores_en_los_secretos()
    {
        var secretos = LineasDelEnvDeEjemplo()
            .Where(linea => !linea.StartsWith('#') && linea.Contains('='))
            .Select(linea => linea.Split('=', 2))
            .Where(par => NombreDeSecreto().IsMatch(par[0]))
            .ToList();

        Assert.NotEmpty(secretos);
        Assert.All(secretos, par => Assert.True(
            par[1].Length == 0 || par[1].StartsWith("change_me") || par[1].StartsWith("cambiar_"),
            $"{par[0]} trae un valor que no es un marcador."));
    }

    [Fact]
    public void Las_cadenas_de_conexion_del_env_de_ejemplo_toman_la_contrasena_de_otra_variable()
    {
        var cadenas = LineasDelEnvDeEjemplo().Where(linea => linea.StartsWith("ConnectionStrings__")).ToList();

        Assert.NotEmpty(cadenas);
        Assert.All(cadenas, cadena =>
        {
            Assert.Contains("_PASSWORD}", cadena);
            Assert.DoesNotContain("change_me", cadena);
        });
    }

    [Theory]
    [InlineData(JwtOptions.SectionName, typeof(JwtOptions))]
    [InlineData(IAOptions.SectionName, typeof(IAOptions))]
    [InlineData(IAOptions.SectionName + "__Terminos", typeof(TerminosIAOptions))]
    [InlineData(ConciliacionOptions.SectionName, typeof(ConciliacionOptions))]
    [InlineData("RateLimiting", typeof(OpcionesDeLimiteDePeticiones))]
    public void El_env_de_ejemplo_documenta_cada_opcion(string seccion, Type opciones)
    {
        var variables = opciones.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is { IsPublic: true } && p.PropertyType != typeof(TerminosIAOptions))
            .Select(p => $"{seccion}__{p.Name}");

        var faltan = variables.Where(variable => !EstaDocumentada(variable)).ToList();
        Assert.Empty(faltan);
    }

    [Theory]
    [InlineData("Cors__OrigenesDelCliente__0")]
    [InlineData("Seguridad__RedesDeProxy__0")]
    [InlineData("ConnectionStrings__Postgres")]
    [InlineData("ConnectionStrings__Mongo")]
    [InlineData("ConnectionStrings__Redis")]
    [InlineData("AuthBootstrap__Email")]
    [InlineData("AuthBootstrap__Password")]
    public void El_env_de_ejemplo_documenta_las_variables_sin_clase_de_opciones(string variable)
        => Assert.True(EstaDocumentada(variable), $"Falta {variable} en .env.example.");

    private static bool EstaDocumentada(string variable)
        => LineasDelEnvDeEjemplo().Any(linea => Regex.IsMatch(linea, $"^(# ?)?{Regex.Escape(variable)}="));

    private static string[] LineasDelEnvDeEjemplo() => File.ReadAllLines(Path.Combine(Raiz, ".env.example"));

    private static IEnumerable<string> Secretos(JsonElement elemento, string ruta)
    {
        if (elemento.ValueKind == JsonValueKind.Object)
        {
            return elemento.EnumerateObject()
                .SelectMany(p => Secretos(p.Value, ruta.Length == 0 ? p.Name : $"{ruta}__{p.Name}"));
        }

        var sensible = ruta.StartsWith("ConnectionStrings") || NombreDeSecreto().IsMatch(ruta);
        return sensible && elemento.ToString().Length > 0 ? [ruta] : [];
    }

    private static string BuscarRaiz()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "MenusNutricionales.slnx")))
        {
            carpeta = carpeta.Parent;
        }

        return carpeta?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
