using System.Threading;
using System.Threading.Tasks;
using Menus.Domain.Abstractions;

namespace Menus.Infrastructure.Cache;

/// <summary>Ping nulo de Redis: devuelve siempre <c>false</c> cuando la API arranca sin cadena de conexión de Redis.</summary>
public sealed class NullRedisPing : IRedisPing
{
    /// <inheritdoc/>
    public Task<bool> PingAsync(CancellationToken ct) => Task.FromResult(false);
}
