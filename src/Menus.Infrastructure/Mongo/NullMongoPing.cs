using System.Threading;
using System.Threading.Tasks;
using Menus.Domain.Abstractions;

namespace Menus.Infrastructure.Mongo;

/// <summary>Ping nulo de MongoDB: devuelve siempre <c>false</c> cuando la API arranca sin cadena de conexión de Mongo.</summary>
public sealed class NullMongoPing : IMongoPing
{
    /// <inheritdoc/>
    public Task<bool> PingAsync(CancellationToken ct) => Task.FromResult(false);
}
