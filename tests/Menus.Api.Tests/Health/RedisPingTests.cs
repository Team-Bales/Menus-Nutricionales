using System;
using System.Threading.Tasks;
using Menus.Infrastructure.Cache;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace Menus.Api.Tests.Health;

/// <summary>Pruebas unitarias de <see cref="RedisPing"/> sin Redis real: cubren éxito, timeout y excepción.</summary>
public sealed class RedisPingTests
{
    [Fact]
    public async Task Ping_exitoso_devuelve_true()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        db.Setup(d => d.PingAsync()).Returns(Task.FromResult(TimeSpan.Zero));

        var ping = new RedisPing(multiplexer.Object);
        var resultado = await ping.PingAsync(CancellationToken.None);

        Assert.True(resultado);
    }

    [Fact]
    public async Task Ping_con_token_cancelado_devuelve_falso_sin_bloquear()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        // El ping nunca completa: el check debe respetar el token y devolver false.
        db.Setup(d => d.PingAsync()).Returns(new TaskCompletionSource<TimeSpan>().Task);

        var ping = new RedisPing(multiplexer.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var resultado = await ping.PingAsync(cts.Token);

        Assert.False(resultado);
    }

    [Fact]
    public async Task Ping_que_lanza_propaga_la_excepcion()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        db.Setup(d => d.PingAsync()).Throws<InvalidOperationException>();

        var ping = new RedisPing(multiplexer.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() => ping.PingAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Ping_que_falla_despues_del_plazo_no_lanza_no_observado()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        var ping = new TaskCompletionSource<TimeSpan>();
        db.Setup(d => d.PingAsync()).Returns(ping.Task);

        var comprobacion = new RedisPing(multiplexer.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var resultado = await comprobacion.PingAsync(cts.Token);

        // El fallo llega cuando el check ya devolvio false: debe quedar observado
        // (Observar lo atrapa) y no disparar UnobservedTaskException tras el GC.
        Assert.False(resultado);

        bool disparo = false;
        void Handler(object? sender, UnobservedTaskExceptionEventArgs e) => disparo = true;
        TaskScheduler.UnobservedTaskException += Handler;
        try
        {
            ping.SetException(new InvalidOperationException("tardio"));
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= Handler;
        }

        Assert.False(disparo, "la excepcion tardia quedo sin observar");
    }
}
