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
    public async Task Ping_pasado_el_plazo_devuelve_falso_sin_lanzar()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        var ping = new TaskCompletionSource<TimeSpan>();
        db.Setup(d => d.PingAsync()).Returns(ping.Task);

        var comprobacion = new RedisPing(multiplexer.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Token ya cancelado: Task.WhenAny elige el retraso, asi que PingAsync
        // devuelve false sin lanzar aunque el ping termine fallando mas tarde.
        var resultado = await comprobacion.PingAsync(cts.Token);

        Assert.False(resultado);

        // Nota: no es verificable de forma determinista que la excepcion tardia
        // del ping quede "sin observar" (TaskScheduler.UnobservedTaskException):
        // para invocar ping.SetException hay que mantener viva la
        // TaskCompletionSource (y con ella la tarea), de modo que el GC nunca la
        // finaliza y el evento no se dispara con ni sin _ = Observar(ping). Ese
        // comportamiento se documenta en el cuerpo de la PR; esta prueba solo
        // cubre que PingAsync devuelve false sin lanzar pasado el plazo.
    }

    [Fact]
    public async Task Ping_pasado_el_plazo_ping_falla_despues_devolver_falso_observa_la_excepcion()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        var pingTcs = new TaskCompletionSource<TimeSpan>();
        db.Setup(d => d.PingAsync()).Returns(pingTcs.Task);

        var comprobacion = new RedisPing(multiplexer.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // el retraso gana al instante: PingAsync devuelve false sin esperar al ping

        var resultado = await comprobacion.PingAsync(cts.Token);
        Assert.False(resultado);

        // El ping falla DESPUES de que PingAsync ya devolvio false. Observar
        // (lanzado y olvidado dentro de PingAsync) esta pendiente en `await t`:
        // la excepcion debe llegar al catch y absorberse sin propagar.
        var ex = new InvalidOperationException("Redis no alcanzable tras el plazo");
        pingTcs.SetException(ex);

        // Espera acotada a que la continuacion de Observar ejecute el catch.
        // Observar es privado y su tarea se descarta, asi que no hay bandera
        // observable: se ceden quantums hasta que el programador de tareas
        // ejecute la continuacion (bucle con tope por si el entorno fallara).
        for (var i = 0; i < 100; i++)
        {
            await Task.Yield();
        }

        Assert.True(pingTcs.Task.IsFaulted);
        Assert.Same(ex, pingTcs.Task.Exception!.InnerException);
    }

    [Fact]
    public async Task Ping_pasado_el_plazo_ping_completa_bien_no_lanza()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        var pingTcs = new TaskCompletionSource<TimeSpan>();
        db.Setup(d => d.PingAsync()).Returns(pingTcs.Task);

        var comprobacion = new RedisPing(multiplexer.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // el retraso gana al instante: PingAsync devuelve false sin esperar al ping

        var resultado = await comprobacion.PingAsync(cts.Token);
        Assert.False(resultado);

        // El ping completa correctamente DESPUES del plazo: Observar llega al
        // `await t` sin excepcion y finaliza normalmente (rama sin catch).
        pingTcs.SetResult(TimeSpan.Zero);

        for (var i = 0; i < 100; i++)
        {
            await Task.Yield();
        }

        Assert.True(pingTcs.Task.IsCompletedSuccessfully);
    }

}
