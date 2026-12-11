using System;
using System.Threading;
using System.Threading.Tasks;
using Menus.Domain.Abstractions;
using StackExchange.Redis;

namespace Menus.Infrastructure.Cache;

/// <summary>Comprueba que Redis esté reachable usando el multiplexer registrado.</summary>
public sealed class RedisPing(IConnectionMultiplexer multiplexer) : IRedisPing
{
    /// <inheritdoc/>
    public async Task<bool> PingAsync(CancellationToken ct)
    {
        // PingAsync no acepta CancellationToken en StackExchange.Redis 3.5:
        // se acota con Task.WhenAny.
        var db = multiplexer.GetDatabase();
        var ping = db.PingAsync();
        var retraso = Task.Delay(TimeSpan.FromSeconds(3), ct);
        var completada = await Task.WhenAny(ping, retraso);

        if (completada != ping)
        {
            // El ping sigue en curso: si falla más tarde, su excepción queda observada y no se pierde sin tratar.
            _ = ping.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            return false;
        }

        await ping;
        return true;
    }
}
