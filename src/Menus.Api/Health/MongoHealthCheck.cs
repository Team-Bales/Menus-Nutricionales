using System;
using System.Threading;
using System.Threading.Tasks;
using Menus.Domain.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Menus.Api.Health;

/// <summary>
/// Comprueba que MongoDB esté reachable. Ausente, inalcanzable o con timeout:
/// <see cref="HealthStatus.Degraded"/>.
/// </summary>
public sealed class MongoHealthCheck : IHealthCheck
{
    private readonly IMongoPing _ping;

    /// <summary>
    /// Crea la comprobación. Si no hay proveedor de ping de Mongo, devuelve
    /// <see cref="HealthStatus.Degraded"/>.
    /// </summary>
    /// <param name="ping">Proveedor de ping de MongoDB.</param>
    public MongoHealthCheck(IMongoPing ping) => _ping = ping;

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        // Cada check tiene un tiempo máximo de 3 s.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(3));

        try
        {
            if (await _ping.PingAsync(cts.Token))
            {
                return HealthCheckResult.Healthy();
            }

            return HealthCheckResult.Degraded();
        }
        catch
        {
            return HealthCheckResult.Degraded();
        }
    }
}
