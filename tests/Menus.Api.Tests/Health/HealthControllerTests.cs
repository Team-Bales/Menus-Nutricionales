using Menus.Api.Controladores;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Threading.Tasks;
using Xunit;

namespace Menus.Api.Tests.Health;

/// <summary>Pruebas unitarias de <see cref="HealthController"/>: cubre el catch que convierte excepciones en 503/Unhealthy.</summary>
public sealed class HealthControllerTests
{
    private static HealthController CrearControlador(Mock<IHealthCheck> check)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddHealthChecks().AddCheck("test", check.Object);
        var proveedor = servicios.BuildServiceProvider();
        var servicio = proveedor.GetRequiredService<HealthCheckService>();
        return new HealthController(servicio)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [Fact]
    public async Task CheckHealth_async_lanza_devuelve_503_y_Unhealthy()
    {
        var check = new Mock<IHealthCheck>();
        check.Setup(c => c.CheckHealthAsync(It.IsAny<HealthCheckContext>(), It.IsAny<CancellationToken>()))
            .Throws<InvalidOperationException>();

        var controlador = CrearControlador(check);

        var resultado = await controlador.Obtener(CancellationToken.None);

        Assert.IsType<EmptyResult>(resultado);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, controlador.HttpContext.Response.StatusCode);
    }

    [Fact]
    public async Task CheckHealth_async_devuelve_Healthy_devuelve_200_y_Healthy()
    {
        var check = new Mock<IHealthCheck>();
        check.Setup(c => c.CheckHealthAsync(It.IsAny<HealthCheckContext>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult(HealthCheckResult.Healthy()));

        var controlador = CrearControlador(check);

        var resultado = await controlador.Obtener(CancellationToken.None);

        Assert.IsType<EmptyResult>(resultado);
        Assert.Equal(StatusCodes.Status200OK, controlador.HttpContext.Response.StatusCode);
    }
}
