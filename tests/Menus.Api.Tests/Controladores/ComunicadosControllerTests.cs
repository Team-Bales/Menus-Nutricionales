using Menus.Api.Controladores;
using Menus.Application.Comun;
using Menus.Application.Comunicados;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Tests.Controladores;

/// <summary>Pruebas de <see cref="ComunicadosController"/>: qué solicitud arma cada acción y qué código devuelve.</summary>
public sealed class ComunicadosControllerTests
{
    private readonly DespachadorFalso _despachador = new();

    private ComunicadosController Controlador => new(_despachador);

    [Fact]
    public async Task Listar_pide_los_vigentes_del_rol()
    {
        IReadOnlyList<ComunicadoDto> lista = [];
        _despachador.Resultado = lista;

        var respuesta = await Controlador.Listar(ct: CancellationToken.None);

        Assert.Same(lista, respuesta);
        Assert.Equal(new ListarComunicadosQuery(), _despachador.Recibida);
    }

    [Fact]
    public async Task Listar_con_recientes_envia_ese_valor_a_la_consulta()
    {
        IReadOnlyList<ComunicadoDto> lista = [];
        _despachador.Resultado = lista;

        var respuesta = await Controlador.Listar(recientes: 3, ct: CancellationToken.None);

        Assert.Same(lista, respuesta);
        Assert.Equal(new ListarComunicadosQuery(3), _despachador.Recibida);
    }

    [Fact]
    public async Task ListarTodos_pide_la_lista_de_administracion()
    {
        IReadOnlyList<ComunicadoDto> lista = [];
        _despachador.Resultado = lista;

        var respuesta = await Controlador.ListarTodos(CancellationToken.None);

        Assert.Same(lista, respuesta);
        Assert.Equal(new ListarTodosLosComunicadosQuery(), _despachador.Recibida);
    }

    [Fact]
    public async Task Publicar_arma_el_comando_y_devuelve_201()
    {
        var creado = new IdCreadoDto(Guid.NewGuid());
        _despachador.Resultado = creado;

        var respuesta = await Controlador.Publicar(new CuerpoDeComunicado("T", "X", "Todos"), CancellationToken.None);

        var resultado = Assert.IsType<CreatedResult>(respuesta);
        Assert.Equal($"/api/comunicados/{creado.Id}", resultado.Location);
        Assert.Same(creado, resultado.Value);
        Assert.Equal(new PublicarComunicadoCommand("T", "X", "Todos"), _despachador.Recibida);
    }

    [Fact]
    public async Task Editar_toma_el_id_de_la_ruta_y_devuelve_204()
    {
        var id = Guid.NewGuid();
        _despachador.Resultado = Unidad.Valor;

        var respuesta = await Controlador.Editar(id, new CuerpoDeComunicado("T", "X", "Personal"), CancellationToken.None);

        Assert.IsType<NoContentResult>(respuesta);
        Assert.Equal(new EditarComunicadoCommand(id, "T", "X", "Personal"), _despachador.Recibida);
    }

    [Fact]
    public async Task Retirar_arma_el_comando_y_devuelve_204()
    {
        var id = Guid.NewGuid();
        _despachador.Resultado = Unidad.Valor;

        var respuesta = await Controlador.Retirar(id, CancellationToken.None);

        Assert.IsType<NoContentResult>(respuesta);
        Assert.Equal(new RetirarComunicadoCommand(id), _despachador.Recibida);
    }
}
