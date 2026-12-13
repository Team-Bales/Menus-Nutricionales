using Menus.Application.Inicio;
using Microsoft.EntityFrameworkCore;

namespace Menus.Infrastructure.Persistence.Consultas;

/// <summary>
/// Implementación de <see cref="IConsultaDePendientesDeAdmin"/> sobre PostgreSQL (#510): cada pendiente del Admin se
/// calcula con un filtro en la base («sin ninguna fila relacionada») y proyecta solo id y nombre. Solo lectura y sin
/// rastreo. No usa <c>ListAsync</c> de los repositorios, que no carga las colecciones de inscripciones ni de dietas
/// autorizadas.
/// </summary>
/// <param name="contexto">Contexto de EF Core.</param>
internal sealed class ConsultaDePendientesDeAdmin(MenusDbContext contexto) : IConsultaDePendientesDeAdmin
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ReferenciaDePendiente>> PacientesSinDietaAsync(CancellationToken ct)
        => await contexto.Pacientes
            .AsNoTracking()
            .Where(p => !p.Dietas.Any())
            .OrderBy(p => p.Nombre)
            .ThenBy(p => p.Id)
            .Select(p => new ReferenciaDePendiente(p.Id, p.Nombre))
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReferenciaDePendiente>> NutricionistasSinDietasAsync(CancellationToken ct)
        => await contexto.Nutricionistas
            .AsNoTracking()
            .Where(n => !n.DietasAutorizadas.Any())
            .OrderBy(n => n.Nombre)
            .ThenBy(n => n.Id)
            .Select(n => new ReferenciaDePendiente(n.Id, n.Nombre))
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReferenciaDePendiente>> DietasSinMenusAsync(CancellationToken ct)
        => await contexto.Dietas
            .AsNoTracking()
            .Where(d => !contexto.Menus.Any(m => m.DietaId == d.Id))
            .OrderBy(d => d.Nombre)
            .ThenBy(d => d.Id)
            .Select(d => new ReferenciaDePendiente(d.Id, d.Nombre))
            .ToListAsync(ct);
}
