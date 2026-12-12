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

    public List<MenuConConsumos> MenusConConsumos { get; set; } =
        [new(MenuId, new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero), "Final", 5)];

    public Exception? Error { get; set; }

    /// <summary>Error que lanza solo la lista de menús con consumos, para no afectar a los demás reportes.</summary>
    public Exception? ErrorAlListarMenus { get; set; }

    public (Guid DietaId, OrdenDeReporte Orden)? UltimaConsultaMenus { get; private set; }
    public (Guid DietaId, int Top, OrdenDeReporte Orden)? UltimaConsultaAlimentos { get; private set; }
    public (Guid RevisorId, OrdenDeReporte Orden)? UltimaConsultaDictamenes { get; private set; }
    public (Guid MenuId, OrdenDeReporte Orden)? UltimaConsultaDesempeno { get; private set; }
    public (IReadOnlyList<Guid> Dietas, bool SoloFinales, OrdenDeReporte Grupos, OrdenDeReporte Niveles, OrdenDeReporte Criterios)? UltimaComparacion { get; private set; }
    public (DateTimeOffset? Desde, DateTimeOffset? Hasta, int Minimo, OrdenDeReporte Correlaciones, OrdenDeReporte Rechazos, OrdenDeReporte Revalorizaciones)? UltimaCorrelacion { get; private set; }
    public Guid? UltimaConsultaMenusConConsumos { get; private set; }

    /// <summary>Veces que se consultó el reporte de alimentos más usados.</summary>
    public int ConsultasDeAlimentos { get; private set; }

    /// <summary>Veces que se consultó la correlación nutricional.</summary>
    public int ConsultasDeCorrelacion { get; private set; }

    public Task<IReadOnlyList<MenuAutomatico>> MenusAutomaticosAsync(Guid dietaId, OrdenDeReporte orden, CancellationToken ct = default)
    {
        UltimaConsultaMenus = (dietaId, orden);
        return Resultado<IReadOnlyList<MenuAutomatico>>([.. Menus]);
    }

    public Task<IReadOnlyList<AlimentoMasUsado>> AlimentosMasUsadosAsync(Guid dietaId, int top, OrdenDeReporte orden, CancellationToken ct = default)
    {
        UltimaConsultaAlimentos = (dietaId, top, orden);
        ConsultasDeAlimentos++;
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
        ConsultasDeCorrelacion++;
        return Resultado(Correlacion);
    }

    public Task<IReadOnlyList<MenuConConsumos>> MenusConConsumosPorDietaAsync(Guid dietaId, CancellationToken ct = default)
    {
        UltimaConsultaMenusConConsumos = dietaId;
        return ErrorAlListarMenus is null
            ? Resultado<IReadOnlyList<MenuConConsumos>>([.. MenusConConsumos])
            : Task.FromException<IReadOnlyList<MenuConConsumos>>(ErrorAlListarMenus);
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
