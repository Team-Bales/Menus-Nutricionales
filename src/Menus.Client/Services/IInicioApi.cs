using Menus.Client.Inicio;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con el endpoint del inicio (#511).</summary>
public interface IInicioApi
{
    /// <summary>Métricas del inicio para el rol de la sesión (<c>GET api/inicio/resumen</c>).</summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La API respondió con un error.</exception>
    Task<ResumenDeInicio> ResumenAsync(CancellationToken ct = default);
}
