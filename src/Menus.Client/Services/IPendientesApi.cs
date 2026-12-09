using Menus.Client.Inicio;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con el endpoint de la cola de pendientes (#512).</summary>
public interface IPendientesApi
{
    /// <summary>Los pendientes del rol de la sesión (<c>GET api/inicio/pendientes</c>).</summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La API respondió con un error.</exception>
    Task<PendientesDeInicio> PendientesAsync(CancellationToken ct = default);
}
