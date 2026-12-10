using System;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;
using Xunit;
using Menus.Infrastructure.Mongo;

namespace Menus.Api.Tests.Health;

/// <summary>Pruebas unitarias de <see cref="MongoPing"/> sin MongoDB real: cubren éxito y excepción.</summary>
public sealed class MongoPingTests
{
    [Fact]
    public async Task Ping_exitoso_devuelve_true()
    {
        var baseDeDatos = new Mock<IMongoDatabase>();
        baseDeDatos
            .Setup(d => d.RunCommandAsync<BsonDocument>(
                It.Is<Command<BsonDocument>>(_ => true),
                It.IsAny<ReadPreference>(),
                It.Is<CancellationToken>(_ => true)))
            .Returns(Task.FromResult(new BsonDocument("ok", 1)));

        var cliente = new Mock<IMongoClient>();
        cliente
            .Setup(c => c.GetDatabase(It.IsAny<string>()))
            .Returns(baseDeDatos.Object);

        var ping = new MongoPing(cliente.Object);
        var resultado = await ping.PingAsync(CancellationToken.None);

        Assert.True(resultado);
    }

    [Fact]
    public async Task Ping_que_lanza_propaga_la_excepcion()
    {
        var baseDeDatos = new Mock<IMongoDatabase>();
        baseDeDatos
            .Setup(d => d.RunCommandAsync<BsonDocument>(
                It.Is<Command<BsonDocument>>(_ => true),
                It.IsAny<ReadPreference>(),
                It.Is<CancellationToken>(_ => true)))
            .Throws<Exception>();

        var cliente = new Mock<IMongoClient>();
        cliente
            .Setup(c => c.GetDatabase(It.IsAny<string>()))
            .Returns(baseDeDatos.Object);

        var ping = new MongoPing(cliente.Object);

        await Assert.ThrowsAsync<Exception>(() => ping.PingAsync(CancellationToken.None));
    }
}
