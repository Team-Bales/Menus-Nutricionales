using Menus.Api.Controladores;
using Menus.Application.Inicio;
using Microsoft.AspNetCore.Authorization;

namespace Menus.Api.Tests.Controladores;

/// <summary>Pruebas de <see cref="PendientesDeInicioController"/>: qué solicitud arma y quién puede llamarlo (#512).</summary>
public sealed class PendientesDeInicioControllerTests
{
    private readonly DespachadorFalso _despachador = new();

    private PendientesDeInicioController Controlador => new(_despachador);

    [Fact]
    public async Task Pendientes_arma_la_consulta_sin_parametros()
    {
        var cola = new PendientesDeInicioDto(1, [new(TiposDePendiente.Revalorizacion, Guid.NewGuid(), null, "Titulo", null, DateTime.UtcNow)]);
        _despachador.Resultado = cola;

        var respuesta = await Controlador.Pendientes(CancellationToken.None);

        Assert.Same(cola, respuesta);
        Assert.Equal(new ObtenerPendientesDeInicioQuery(), _despachador.Recibida);
    }

    [Fact]
    public void Pendientes_exige_sesion_pero_no_un_rol_concreto()
    {
        var autorizacion = typeof(PendientesDeInicioController).GetMethod(nameof(PendientesDeInicioController.Pendientes))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Null(autorizacion.Policy);
        Assert.Null(autorizacion.Roles);
    }
}
