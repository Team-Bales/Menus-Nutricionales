using System.Reflection;
using System.Xml.Linq;

namespace Menus.Architecture.Tests;

/// <summary>
/// Reglas de dependencia entre capas (#539) y los helpers que las comprueban. La dependencia se mira en dos sitios:
/// los ensamblados que el código de la capa usa de verdad (<see cref="Assembly.GetReferencedAssemblies"/>) y las
/// <c>ProjectReference</c> de su <c>.csproj</c>, que cazan una referencia declarada aunque todavía no se use.
/// </summary>
internal static class Capas
{
    public const string Domain = "Menus.Domain";
    public const string Application = "Menus.Application";
    public const string Infrastructure = "Menus.Infrastructure";
    public const string Api = "Menus.Api";
    public const string Client = "Menus.Client";

    /// <summary>
    /// Paquetes de infraestructura y de web que ni el dominio ni la aplicación pueden usar: sin esta lista, una capa
    /// interna podría depender de EF Core o de ASP.NET sin referenciar a ninguna capa externa del proyecto.
    /// </summary>
    public static readonly string[] PaquetesDeInfraestructura =
    [
        "Microsoft.EntityFrameworkCore", "Npgsql", "MongoDB", "StackExchange.Redis", "BCrypt.Net",
        "Microsoft.AspNetCore",
    ];

    /// <summary>Carga el ensamblado de una capa por su nombre.</summary>
    public static Assembly Cargar(string capa) => Assembly.Load(new AssemblyName(capa));

    /// <summary>Nombres de los ensamblados que usa el ensamblado de la capa.</summary>
    public static IEnumerable<string> EnsambladosUsados(string capa)
        => Cargar(capa).GetReferencedAssemblies().Select(a => a.Name!);

    /// <summary>Nombres de los proyectos que declara el <c>.csproj</c> de la capa con <c>ProjectReference</c>.</summary>
    public static IEnumerable<string> ProyectosReferenciados(string capa)
    {
        var csproj = Path.Combine(RaizDelRepositorio(), "src", capa, $"{capa}.csproj");
        return XDocument.Load(csproj).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string)r.Attribute("Include")!).Replace('\\', '/')));
    }

    /// <summary>Paquetes NuGet que declara el <c>.csproj</c> de la capa, estén o no en uso todavía.</summary>
    public static IEnumerable<string> PaquetesReferenciados(string capa)
        => XDocument.Load(Path.Combine(RaizDelRepositorio(), "src", capa, $"{capa}.csproj"))
            .Descendants("PackageReference").Select(r => (string)r.Attribute("Include")!);

    /// <summary>
    /// Devuelve las referencias que coinciden con algún nombre prohibido: igual al nombre o dentro de su espacio de
    /// nombres (<c>Npgsql</c> prohíbe <c>Npgsql.EntityFrameworkCore.PostgreSQL</c>, pero no <c>NpgsqlFoo</c>).
    /// </summary>
    public static IReadOnlyList<string> Infracciones(IEnumerable<string> referencias, IEnumerable<string> prohibidos)
    {
        var lista = prohibidos.ToList();
        return [.. referencias.Where(r => lista.Any(p => r == p || r.StartsWith(p + ".", StringComparison.Ordinal))).Distinct().Order()];
    }

    private static string RaizDelRepositorio()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MenusNutricionales.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("No se encontró MenusNutricionales.slnx subiendo desde el directorio de las pruebas.");
    }
}
