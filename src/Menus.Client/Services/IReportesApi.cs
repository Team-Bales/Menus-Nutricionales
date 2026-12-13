using Menus.Client.Reportes;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los seis endpoints de reportes.</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión y el orden pedido. Si la API responde con un
/// error, lanza <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface IReportesApi
{
    /// <summary>Menús generados automáticamente para una dieta (<c>GET api/reportes/menus-automaticos</c>).</summary>
    Task<IReadOnlyList<MenuAutomatico>> MenusAutomaticosAsync(Guid dietaId, OrdenDeReporte orden, CancellationToken ct = default);

    /// <summary>Alimentos más usados en los menús finales de una dieta (<c>GET api/reportes/alimentos-mas-usados</c>).</summary>
    Task<IReadOnlyList<AlimentoMasUsado>> AlimentosMasUsadosAsync(Guid dietaId, int top, OrdenDeReporte orden, CancellationToken ct = default);

    /// <summary>Dictámenes registrados por un revisor (<c>GET api/reportes/dictamenes</c>).</summary>
    Task<IReadOnlyList<Dictamen>> DictamenesAsync(Guid revisorId, OrdenDeReporte orden, CancellationToken ct = default);

    /// <summary>Desempeño de los pacientes ante un menú (<c>GET api/reportes/desempeno-menu</c>).</summary>
    Task<IReadOnlyList<DesempenoItem>> DesempenoMenuAsync(Guid menuId, OrdenDeReporte orden, CancellationToken ct = default);

    /// <summary>Comparación de dos o más dietas en tres dimensiones (<c>GET api/reportes/comparacion-dietas</c>).</summary>
    Task<ComparacionDietas> ComparacionDietasAsync(
        IReadOnlyList<Guid> dietas,
        bool soloFinales,
        OrdenDeReporte porGrupo,
        OrdenDeReporte porNivel,
        OrdenDeReporte criterios,
        CancellationToken ct = default);

    /// <summary>Correlación nutricional en tres partes (<c>GET api/reportes/correlacion-nutricional</c>).</summary>
    Task<CorrelacionNutricional> CorrelacionNutricionalAsync(
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        int minimoConsumos,
        OrdenDeReporte correlaciones,
        OrdenDeReporte rechazos,
        OrdenDeReporte revalorizaciones,
        CancellationToken ct = default);

    /// <summary>Menús de una dieta con su conteo de consumos (<c>GET api/reportes/desempeno-menu/menus</c>).</summary>
    Task<IReadOnlyList<MenuConConsumos>> MenusConConsumosPorDietaAsync(Guid dietaId, CancellationToken ct = default);
}
