using Menus.Api.Controladores;
using Menus.Application.Inicio;
using Microsoft.AspNetCore.Authorization;

namespace Menus.Api.Tests.Controladores;

/// <summary>Pruebas de <see cref="InicioController"/>: qué solicitud arma y quién puede llamarlo (#511).</summary>
public sealed class InicioControllerTests
{
    private readonly DespachadorFalso _despachador = new();

    private InicioController Controlador => new(_despachador);

    [Fact]
    public async Task Resumen_arma_la_consulta_sin_parametros()
    {
        var resumen = new ResumenDeInicioDto([new("salas", "Salas", 3m)]);
        _despachador.Resultado = resumen;

        var respuesta = await Controlador.Resumen(CancellationToken.None);

        Assert.Same(resumen, respuesta);
        Assert.Equal(new ObtenerResumenDeInicioQuery(), _despachador.Recibida);
    }

    [Fact]
    public void Resumen_exige_sesion_pero_no_un_rol_concreto()
    {
        var autorizacion = typeof(InicioController).GetMethod(nameof(InicioController.Resumen))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Null(autorizacion.Policy);
        Assert.Null(autorizacion.Roles);
    }
}
