using System.Threading;
using System.Threading.Tasks;

namespace Menus.Domain.Abstractions;

/// <summary>Comprueba que MongoDB esté reachable.</summary>
public interface IMongoPing
{
    /// <summary>Devuelve true si Mongo responde al ping.</summary>
    Task<bool> PingAsync(CancellationToken ct);
}
