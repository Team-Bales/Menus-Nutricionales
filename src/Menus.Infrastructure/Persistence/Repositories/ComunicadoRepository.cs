using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Menus.Infrastructure.Persistence.Repositories;

/// <summary>Repositorio de <see cref="Comunicado"/> sobre EF Core (#513).</summary>
public sealed class ComunicadoRepository : Repository<Comunicado, Guid>, IComunicadoRepository
{
    /// <param name="context">Contexto de persistencia.</param>
    public ComunicadoRepository(MenusDbContext context) : base(context)
    {
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Comunicado>> ListarVigentesAsync(
        IReadOnlyCollection<DestinatarioDeComunicado> destinatarios, CancellationToken cancellationToken = default)
        => await Context.Comunicados
            .Where(c => c.FechaRetiro == null && destinatarios.Contains(c.Destinatario))
            .ToListAsync(cancellationToken);
}
