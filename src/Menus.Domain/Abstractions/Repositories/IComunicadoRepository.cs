using Menus.Domain.Entidades;

namespace Menus.Domain.Abstractions.Repositories;

/// <summary>Repositorio de <see cref="Comunicado"/> (#513).</summary>
public interface IComunicadoRepository : IRepository<Comunicado, Guid>
{
    /// <summary>Los comunicados sin retirar dirigidos a alguno de esos destinatarios.</summary>
    /// <param name="destinatarios">Destinatarios que interesan.</param>
    /// <param name="cantidad">Cuantos devolver como máximo, de los más recientes; si es nulo, todos.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    Task<IReadOnlyList<Comunicado>> ListarVigentesAsync(
        IReadOnlyCollection<DestinatarioDeComunicado> destinatarios, int? cantidad = null,
        CancellationToken cancellationToken = default);
}
