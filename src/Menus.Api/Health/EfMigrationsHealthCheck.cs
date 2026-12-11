using System;
using System.Threading;
using System.Threading.Tasks;
using Menus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Menus.Api.Health;

/// <summary>
/// Comprueba si hay migraciones de Entity Framework pendientes.
/// Migraciones pendientes o error al consultarlas: <see cref="HealthStatus.Unhealthy"/>.
/// </summary>
public sealed class EfMigrationsHealthCheck : IHealthCheck
{
    private readonly MenusDbContext _context;

    /// <summary>
    /// Crea la comprobación con el contexto de base de datos.
    /// </summary>
    /// <param name="context">Contexto de EF Core sobre PostgreSQL.</param>
    public EfMigrationsHealthCheck(MenusDbContext context) => _context = context;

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
            var pendientes = await _context.Database.GetPendingMigrationsAsync(cts.Token);
            if (pendientes.Any())
            {
                return HealthCheckResult.Unhealthy();
            }

            return HealthCheckResult.Healthy();
        }
        catch
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
