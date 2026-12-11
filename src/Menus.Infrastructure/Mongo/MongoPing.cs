using System;
using System.Threading;
using System.Threading.Tasks;
using Menus.Domain.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Menus.Infrastructure.Mongo;

/// <summary>Comprueba que MongoDB esté reachable usando el cliente registrado.</summary>
public sealed class MongoPing(IMongoClient cliente) : IMongoPing
{
    /// <inheritdoc/>
    public async Task<bool> PingAsync(CancellationToken ct)
    {
        await cliente.GetDatabase("admin")
            .RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: ct);
        return true;
    }
}
