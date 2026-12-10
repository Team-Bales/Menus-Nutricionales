using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Menus.Infrastructure.Persistence;

namespace Menus.Api.Health;

/// <summary>
/// Comprueba la conectividad con PostgreSQL. Sin conexión, el resultado es <see cref="HealthStatus.Unhealthy"/>.
/// </summary>
public sealed class PostgresHealthCheck : IHealthCheck
{
    private readonly MenusDbContext _context;

    /// <summary>
    /// Crea la comprobación con el contexto de base de datos.
    /// </summary>
    /// <param name="context">Contexto de EF Core sobre PostgreSQL.</param>
    public PostgresHealthCheck(MenusDbContext context) => _context = context;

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
            if (await _context.Database.CanConnectAsync(cts.Token))
            {
                return HealthCheckResult.Healthy();
            }

            return HealthCheckResult.Unhealthy();
        }
        catch
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
