using System.Reflection;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Cada pantalla y componente del catálogo pide solo las interfaces de los recursos que usa (issue #529).
/// Si una pantalla agrega una dependencia nueva, esta prueba obliga a declararla aquí a propósito.
/// </summary>
public sealed class DependenciasDelCatalogoTests
{
    private static readonly string[] EsperadoPorPantalla =
    [
        "Menus.Client.Pages.CatalogoAlimentos: IAlimentosApi, INomencladoresApi",
        "Menus.Client.Pages.CatalogoDietas: IDietasApi, INomencladoresApi",
        "Menus.Client.Pages.CatalogoPlatos: INomencladoresApi, IPlatosApi",
        "Menus.Client.Pages.ConfeccionarMenuManual: IAlimentosApi, IDietasApi, IPlatosApi",
        "Menus.Client.Pages.DetalleAlimento: IAlimentosApi, INomencladoresApi",
        "Menus.Client.Pages.DetalleDieta: IDietasApi, INomencladoresApi",
        "Menus.Client.Pages.DetalleNutricionista: IDietasApi, INomencladoresApi",
        "Menus.Client.Pages.DetallePaciente: IDietasApi",
        "Menus.Client.Pages.DetallePlato: IAlimentosApi, IPlatosApi",
        "Menus.Client.Pages.DisponibilidadCaloricaDeLaDieta: IDietasApi",
        "Menus.Client.Pages.EditarNutricionista: INomencladoresApi",
        "Menus.Client.Pages.FormularioAlimento: IAlimentosApi, INomencladoresApi",
        "Menus.Client.Pages.FormularioDieta: IDietasApi, INomencladoresApi",
        "Menus.Client.Pages.FormularioNutricionista: INomencladoresApi",
        "Menus.Client.Pages.FormularioPlato: IAlimentosApi, INomencladoresApi, IPlatosApi",
        "Menus.Client.Pages.GeneracionDeMenus: IDietasApi, INomencladoresApi",
        "Menus.Client.Pages.Home: IDietasApi",
        "Menus.Client.Pages.Nomencladores: INomencladoresApi, IRestriccionesApi",
        "Menus.Client.Pages.Nutricionistas: INomencladoresApi",
        "Menus.Client.Pages.Pacientes: IDietasApi",
        "Menus.Client.Pages.ReportesAlimentosMasUsados: IDietasApi",
        "Menus.Client.Pages.ReportesComparacionDietas: IDietasApi",
        "Menus.Client.Pages.ReportesDesempenoMenu: IDietasApi",
        "Menus.Client.Pages.ReportesMenusAutomaticos: IDietasApi",
        "Menus.Client.Shared.FichaNutricional: IFichasNutricionalesApi",
    ];

    private static readonly Type[] InterfacesDeRecurso =
    [
        typeof(INomencladoresApi),
        typeof(IDietasApi),
        typeof(IRestriccionesApi),
        typeof(IAlimentosApi),
        typeof(IPlatosApi),
        typeof(IFichasNutricionalesApi),
    ];

    [Fact]
    public void Cada_componente_inyecta_solo_las_interfaces_de_recurso_que_usa()
    {
        var reales = typeof(NomencladoresApi).Assembly.GetTypes()
            .Select(t => new
            {
                Nombre = t.FullName,
                Inyectadas = t
                    .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(p => p.IsDefined(typeof(InjectAttribute), inherit: true))
                    .Select(p => p.PropertyType)
                    .Intersect(InterfacesDeRecurso)
                    .Select(i => i.Name)
                    .OrderBy(n => n, StringComparer.Ordinal)
                    .ToArray(),
            })
            .Where(c => c.Inyectadas.Length > 0)
            .Select(c => $"{c.Nombre}: {string.Join(", ", c.Inyectadas)}")
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(EsperadoPorPantalla.OrderBy(s => s, StringComparer.Ordinal), reales);
    }
}
