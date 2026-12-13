using System.Threading;
using System.Threading.Tasks;

namespace Menus.Domain.Abstractions;

/// <summary>Comprueba que Redis esté reachable.</summary>
public interface IRedisPing
{
    /// <summary>Devuelve true si Redis responde al ping.</summary>
    Task<bool> PingAsync(CancellationToken ct);
}
