using Menus.Client.Reportes;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con el listado de menús que necesita el reporte de desempeño.</summary>
public interface IMenusApi
{
    /// <summary>
    /// Los menús de una dieta, del más reciente al más antiguo (<c>GET api/menus</c>), para elegir uno en el
    /// reporte de desempeño. Devuelve hasta 100; es lo que muestra el selector.
    /// </summary>
    Task<IReadOnlyList<MenuResumen>> ListarMenusAsync(Guid dietaId, CancellationToken ct = default);
}
