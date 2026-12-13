using Menus.Api.Controladores;
using Menus.Application.Comun;
using Menus.Application.IA;
using Menus.Application.IA.ConsultarIA;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Tests.Controladores;

/// <summary>
/// Pruebas de <see cref="IAController"/>: qué solicitud arma la acción y qué código devuelve.
/// Los errores los traduce el manejador global, que tiene sus propias pruebas.
/// </summary>
public sealed class IAControllerTests
{
    private readonly DespachadorFalso _despachador = new();

    private IAController Controlador => new(_despachador);

    [Fact]
    public async Task Consultar_ExplicarAnalisis_arma_la_consulta_y_responde_200()
    {
        var valoracionId = Guid.NewGuid();
        var respuesta = new RespuestaIADto(
            "Resumen",
            [new SeccionDto("Título", "Texto")],
            ["Rec"],
            ["Adv"],
            ["valoracion"],
            GeneradoPorIA: true);
        _despachador.Resultado = respuesta;

        var resultado = await Controlador.Consultar(
            new CuerpoDeConsultaIA("ExplicarAnalisis", valoracionId, ["valoracion", "aceptacion"], "¿Por qué?"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(resultado.Result);
        Assert.Same(respuesta, ok.Value);

        var recibida = Assert.IsType<ConsultarIAQuery>(_despachador.Recibida);
        Assert.Equal(TareaIA.ExplicarAnalisis, recibida.Tarea);
        Assert.Equal(valoracionId, recibida.ValoracionId);
        Assert.NotNull(recibida.Bloques);
        Assert.Equal(["valoracion", "aceptacion"], recibida.Bloques.ToArray());
        Assert.Equal("¿Por qué?", recibida.Pregunta);
    }

    [Fact]
    public async Task Consultar_SugerirAcciones_arma_la_consulta_y_responde_200()
    {
        var valoracionId = Guid.NewGuid();
        var respuesta = new RespuestaIADto(
            "Resumen",
            [new SeccionDto("Título", "Texto")],
            ["Rec"],
            ["Adv"],
            ["valoracion", "aceptacion", "ficha"],
            GeneradoPorIA: true);
        _despachador.Resultado = respuesta;

        var resultado = await Controlador.Consultar(
            new CuerpoDeConsultaIA("SugerirAcciones", valoracionId, ["valoracion", "aceptacion", "ficha"], "¿Qué hacer?"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(resultado.Result);
        Assert.Same(respuesta, ok.Value);

        var recibida = Assert.IsType<ConsultarIAQuery>(_despachador.Recibida);
        Assert.Equal(TareaIA.SugerirAcciones, recibida.Tarea);
        Assert.Equal(valoracionId, recibida.ValoracionId);
        Assert.NotNull(recibida.Bloques);
        Assert.Equal(["valoracion", "aceptacion", "ficha"], recibida.Bloques.ToArray());
        Assert.Equal("¿Qué hacer?", recibida.Pregunta);
    }

    [Fact]
    public async Task Consultar_GuionParaPaciente_arma_la_consulta_sin_pregunta_y_responde_200()
    {
        var valoracionId = Guid.NewGuid();
        var respuesta = new RespuestaIADto(
            "Resumen",
            [new SeccionDto("Paso 1", "Texto")],
            [],
            [],
            ["valoracion", "aceptacion"],
            GeneradoPorIA: true);
        _despachador.Resultado = respuesta;

        var resultado = await Controlador.Consultar(
            new CuerpoDeConsultaIA("GuionParaPaciente", valoracionId, ["valoracion", "aceptacion"], null),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(resultado.Result);
        Assert.Same(respuesta, ok.Value);

        var recibida = Assert.IsType<ConsultarIAQuery>(_despachador.Recibida);
        Assert.Equal(TareaIA.GuionParaPaciente, recibida.Tarea);
        Assert.Equal(valoracionId, recibida.ValoracionId);
        Assert.NotNull(recibida.Bloques);
        Assert.Equal(["valoracion", "aceptacion"], recibida.Bloques.ToArray());
        Assert.Null(recibida.Pregunta);
    }

    [Fact]
    public async Task Consultar_sin_bloques_usa_null_para_que_el_validador_aplique_los_por_defecto()
    {
        var valoracionId = Guid.NewGuid();
        var respuesta = new RespuestaIADto("Resumen", [], [], [], [], GeneradoPorIA: false);
        _despachador.Resultado = respuesta;

        await Controlador.Consultar(
            new CuerpoDeConsultaIA("ExplicarAnalisis", valoracionId, null, null),
            CancellationToken.None);

        var recibida = Assert.IsType<ConsultarIAQuery>(_despachador.Recibida);
        Assert.Equal(TareaIA.ExplicarAnalisis, recibida.Tarea);
        Assert.Equal(valoracionId, recibida.ValoracionId);
        Assert.Null(recibida.Bloques);
        Assert.Null(recibida.Pregunta);
    }

    [Fact]
    public async Task Consultar_lista_vacia_de_bloques_usa_null()
    {
        var valoracionId = Guid.NewGuid();
        var respuesta = new RespuestaIADto("Resumen", [], [], [], [], GeneradoPorIA: false);
        _despachador.Resultado = respuesta;

        await Controlador.Consultar(
            new CuerpoDeConsultaIA("ExplicarAnalisis", valoracionId, [], null),
            CancellationToken.None);

        var recibida = Assert.IsType<ConsultarIAQuery>(_despachador.Recibida);
        Assert.Equal(TareaIA.ExplicarAnalisis, recibida.Tarea);
        Assert.Equal(valoracionId, recibida.ValoracionId);
        Assert.Null(recibida.Bloques);
        Assert.Null(recibida.Pregunta);
    }

    [Fact]
    public void El_cuerpo_expone_lo_que_recibe()
    {
        var valoracionId = Guid.NewGuid();
        var cuerpo = new CuerpoDeConsultaIA("ExplicarAnalisis", valoracionId, ["valoracion"], "¿Por qué?");

        Assert.Equal("ExplicarAnalisis", cuerpo.Tarea);
        Assert.Equal(valoracionId, cuerpo.ValoracionId);
        Assert.Equal(["valoracion"], cuerpo.Bloques);
        Assert.Equal("¿Por qué?", cuerpo.Pregunta);
    }
}
