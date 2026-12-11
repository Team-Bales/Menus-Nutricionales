using Menus.Api.Controladores;
using Menus.Application.GestionDeMenus.ConfeccionarMenuManual;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Tests.Controladores;

/// <summary>Pruebas de <see cref="MenusController.ConfeccionarManual"/>: qué comando arma y qué código devuelve.</summary>
public sealed class ConfeccionarMenuManualControllerTests
{
    private static readonly Guid Dieta = Guid.NewGuid();
    private readonly DespachadorFalso _despachador = new();

    private MenusController Controlador => new(_despachador);

    [Fact]
    public async Task ConfeccionarManual_arma_el_comando_con_la_dieta_de_la_ruta_y_responde_201()
    {
        var dietaId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var rechazado = Guid.NewGuid();
        var creado = new ConfeccionarMenuManualResultado(Guid.NewGuid(), ["Advertencia de prueba"]);
        _despachador.Resultado = creado;

        var cuerpo = new CuerpoDeConfeccionManual([itemId], rechazado);

        var respuesta = await Controlador.ConfeccionarManual(dietaId, cuerpo, CancellationToken.None);

        var resultado = Assert.IsType<CreatedResult>(respuesta);
        Assert.Equal($"/api/menus/{creado.Id}", resultado.Location);
        Assert.Same(creado, resultado.Value);

        var comando = Assert.IsType<ConfeccionarMenuManualCommand>(_despachador.Recibida);
        Assert.Equal(dietaId, comando.DietaId);
        Assert.Equal([itemId], comando.ItemIds);
        Assert.Equal(rechazado, comando.MenuRechazadoId);
    }

    [Fact]
    public async Task ConfeccionarManual_sin_menu_rechazado_envia_nulo()
    {
        var dietaId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        _despachador.Resultado = new ConfeccionarMenuManualResultado(Guid.NewGuid(), []);

        var cuerpo = new CuerpoDeConfeccionManual([itemId], null);

        await Controlador.ConfeccionarManual(dietaId, cuerpo, CancellationToken.None);

        var comando = Assert.IsType<ConfeccionarMenuManualCommand>(_despachador.Recibida);
        Assert.Null(comando.MenuRechazadoId);
    }

    [Fact]
    public async Task ConfeccionarManual_sin_items_en_el_cuerpo_los_envia_vacios_para_que_el_validador_responda_422()
    {
        // Program.cs suprime el [Required] implícito: un cuerpo «{}» llega con ItemIds nulo y no debe ser un 500.
        _despachador.Resultado = new ConfeccionarMenuManualResultado(Guid.NewGuid(), []);

        await Controlador.ConfeccionarManual(Dieta, new CuerpoDeConfeccionManual(null!, null), CancellationToken.None);

        var comando = Assert.IsType<ConfeccionarMenuManualCommand>(_despachador.Recibida);
        Assert.Empty(comando.ItemIds);
    }

    [Fact]
    public async Task ConfeccionarManual_con_cuerpo_nulo_responde_422()
    {
        var respuesta = await Controlador.ConfeccionarManual(Dieta, null!, CancellationToken.None);

        Assert.IsType<UnprocessableEntityObjectResult>(respuesta);
    }
}
