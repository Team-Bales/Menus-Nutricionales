using Menus.Application.Tests.Salas;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;

namespace Menus.Application.Tests.Comunicados;

/// <summary>Comunicados y usuarios en memoria para probar los casos de uso del #513 sin EF Core (ADR-010, §9).</summary>
internal sealed class BancoDeComunicadosFalso : IComunicadoRepository, IUsuarioRepository
{
    public List<Comunicado> Comunicados { get; } = [];

    public List<Usuario> Usuarios { get; } = [];

    public UnidadDeTrabajoFalsaDeSalas UnidadDeTrabajo { get; } = new();

    public Comunicado Agregar(
        string titulo, DestinatarioDeComunicado destinatario = DestinatarioDeComunicado.Todos, int haceDias = 0,
        bool retirado = false, Guid? publicadoPor = null)
    {
        var comunicado = new Comunicado(
            Guid.NewGuid(), titulo, "Texto de " + titulo, destinatario, publicadoPor ?? Guid.NewGuid(),
            DateTime.UtcNow.AddDays(-haceDias));
        if (retirado)
        {
            comunicado.Retirar(DateTime.UtcNow);
        }

        Comunicados.Add(comunicado);
        return comunicado;
    }

    public Task<IReadOnlyList<Comunicado>> ListarVigentesAsync(
        IReadOnlyCollection<DestinatarioDeComunicado> destinatarios, int? cantidad = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = Comunicados
            .Where(c => c.EstaVigente && destinatarios.Contains(c.Destinatario))
            .OrderByDescending(c => c.FechaPublicacion)
            .ToList();
        if (cantidad is { } n && n > 0)
        {
            resultado = resultado.Take(n).ToList();
        }

        return Task.FromResult<IReadOnlyList<Comunicado>>(resultado);
    }

    Task<Comunicado?> Menus.Domain.Abstractions.IRepository<Comunicado, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => Task.FromResult(Comunicados.Find(c => c.Id == id));

    Task<IReadOnlyList<Comunicado>> Menus.Domain.Abstractions.IRepository<Comunicado, Guid>.ListAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Comunicado>>([.. Comunicados]);

    public Task AddAsync(Comunicado entity, CancellationToken cancellationToken = default)
    {
        Comunicados.Add(entity);
        return Task.CompletedTask;
    }

    public void Remove(Comunicado entity) => Comunicados.Remove(entity);

    public Task<Usuario?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Usuarios.Find(u => u.Id == id));

    public Task<IReadOnlyList<Usuario>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Usuario>>([.. Usuarios.Where(u => ids.Contains(u.Id))]);

    public Task<Usuario?> GetByEmailAsync(string emailNormalizado, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<bool> ExisteEmailAsync(string emailNormalizado, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    Task<IReadOnlyList<Usuario>> Menus.Domain.Abstractions.IRepository<Usuario, Guid>.ListAsync(CancellationToken cancellationToken)
        => throw new NotSupportedException();

    public Task AddAsync(Usuario entity, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public void Remove(Usuario entity) => throw new NotSupportedException();
}
