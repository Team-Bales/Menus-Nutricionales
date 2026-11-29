using Menus.Client.Reportes;
using Menus.Client.Services;

namespace Menus.Client.Tests.Pages;

/// <summary>Falso de <see cref="IReportesApi"/> para las pruebas bUnit de las páginas de reportes (#91).</summary>
internal sealed class ReportesApiFalsa : IReportesApi
{
    public static readonly Guid RevisorId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    public static readonly Guid MenuId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    public static readonly Guid AlimentoId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    public List<MenuAutomatico> Menus { get; set; } =
        [new(MenuId, "Ana Pérez", new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero), 12, "50 % plato fuerte", "Cereales")];

    public List<AlimentoMasUsado> Alimentos { get; set; } =
        [new(AlimentoId, "Avena", "Medio", "Cereales", 3)];

    public List<Dictamen> Dictamenes { get; set; } =
        [new(MenuId, "Dieta basal", "Ana Pérez", new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero), true, "Cumple", null)];

    public List<DesempenoItem> Desempeno { get; set; } =
        [new(AlimentoId, "Avena", "Alimento", "Medio", 4, 3, 1, 0.75m)];

    public ComparacionDietas Comparacion { get; set; } = new(
        [new(CatalogoApiFalsa.DietaId, "Dieta basal", "Cereales", 3, 75m)],
        [new(CatalogoApiFalsa.DietaId, "Dieta basal", "Medio", 3, 75m)],
        [new(CatalogoApiFalsa.DietaId, "Dieta basal", MenuId, "Final", 3, 3, true, true, null, true, null, true, null)]);

    public CorrelacionNutricional Correlacion { get; set; } = new(
        [new(CatalogoApiFalsa.DietaId, "Dieta basal", 4, 0.5m)],
        [new(AlimentoId, "Avena", "Alimento", "Ana Pérez", 5, 2, 0.4m, "Dieta basal")],
        [new(Guid.NewGuid(), Guid.NewGuid(), "Luis Gómez", "Sala 101", "Dieta basal", 4, 3.5m, 0.5m)]);

    public ApiException? Error { get; set; }

    public (Guid DietaId, OrdenDeReporte Orden)? UltimaConsultaMenus { get; private set; }
    public (Guid DietaId, int Top, OrdenDeReporte Orden)? UltimaConsultaAlimentos { get; private set; }
    public (Guid RevisorId, OrdenDeReporte Orden)? UltimaConsultaDictamenes { get; private set; }
    public (Guid MenuId, OrdenDeReporte Orden)? UltimaConsultaDesempeno { get; private set; }
    public (IReadOnlyList<Guid> Dietas, bool SoloFinales, OrdenDeReporte Grupos, OrdenDeReporte Niveles, OrdenDeReporte Criterios)? UltimaComparacion { get; private set; }
    public (DateTimeOffset? Desde, DateTimeOffset? Hasta, int Minimo, OrdenDeReporte Correlaciones, OrdenDeReporte Rechazos, OrdenDeReporte Revalorizaciones)? UltimaCorrelacion { get; private set; }

    public Task<IReadOnlyList<MenuAutomatico>> MenusAutomaticosAsync(Guid dietaId, OrdenDeReporte orden, CancellationToken ct = default)
    {
        UltimaConsultaMenus = (dietaId, orden);
        return Resultado<IReadOnlyList<MenuAutomatico>>([.. Menus]);
    }

    public Task<IReadOnlyList<AlimentoMasUsado>> AlimentosMasUsadosAsync(Guid dietaId, int top, OrdenDeReporte orden, CancellationToken ct = default)
    {
        UltimaConsultaAlimentos = (dietaId, top, orden);
        return Resultado<IReadOnlyList<AlimentoMasUsado>>([.. Alimentos]);
    }

    public Task<IReadOnlyList<Dictamen>> DictamenesAsync(Guid revisorId, OrdenDeReporte orden, CancellationToken ct = default)
    {
        UltimaConsultaDictamenes = (revisorId, orden);
        return Resultado<IReadOnlyList<Dictamen>>([.. Dictamenes]);
    }

    public Task<IReadOnlyList<DesempenoItem>> DesempenoMenuAsync(Guid menuId, OrdenDeReporte orden, CancellationToken ct = default)
    {
        UltimaConsultaDesempeno = (menuId, orden);
        return Resultado<IReadOnlyList<DesempenoItem>>([.. Desempeno]);
    }

    public Task<ComparacionDietas> ComparacionDietasAsync(
        IReadOnlyList<Guid> dietas,
        bool soloFinales,
        OrdenDeReporte porGrupo,
        OrdenDeReporte porNivel,
        OrdenDeReporte criterios,
        CancellationToken ct = default)
    {
        UltimaComparacion = (dietas, soloFinales, porGrupo, porNivel, criterios);
        return Resultado(Comparacion);
    }

    public Task<CorrelacionNutricional> CorrelacionNutricionalAsync(
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        int minimoConsumos,
        OrdenDeReporte correlaciones,
        OrdenDeReporte rechazos,
        OrdenDeReporte revalorizaciones,
        CancellationToken ct = default)
    {
        UltimaCorrelacion = (desde, hasta, minimoConsumos, correlaciones, rechazos, revalorizaciones);
        return Resultado(Correlacion);
    }

    private async Task<T> Resultado<T>(T valor)
    {
        await Task.Yield();
        if (Error is not null)
        {
            throw Error;
        }

        return valor;
    }
}

/// <summary>Falso de <see cref="IMenusApi"/> para el selector del reporte de desempeño.</summary>
internal sealed class MenusApiFalsa : IMenusApi
{
    public List<MenuResumen> Menus { get; set; } =
        [new(ReportesApiFalsa.MenuId, new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc), "Final", true)];

    public ApiException? Error { get; set; }
    public Guid? UltimaDieta { get; private set; }

    public async Task<IReadOnlyList<MenuResumen>> ListarMenusAsync(Guid dietaId, CancellationToken ct = default)
    {
        UltimaDieta = dietaId;
        await Task.Yield();
        if (Error is not null)
        {
            throw Error;
        }

        return [.. Menus];
    }
}
