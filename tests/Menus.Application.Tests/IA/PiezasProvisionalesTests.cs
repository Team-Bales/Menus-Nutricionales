using Menus.Application.IA;
using Menus.Application.IA.Orquestacion;
using Menus.Application.IA.Orquestacion.Provisionales;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas de las piezas provisionales del orquestador (#330) que aún no ha reemplazado ningún issue: la caché nula
/// y el intérprete de la respuesta del modelo. Las piezas del #326 (constructor y auditor del prompt) tienen su
/// propia suite en <see cref="ConstructorDePromptTests"/> y <see cref="AuditorDePromptTests"/>.
/// </summary>
public sealed class PiezasProvisionalesTests
{
    // ---- caché ----

    [Fact]
    public async Task La_cache_nula_nunca_encuentra_nada()
    {
        var cache = new CacheDeRespuestasIANula();
        var respuesta = new RespuestaIADto("x", [], [], [], [], true);

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", respuesta, CancellationToken.None);

        Assert.Null(await cache.ObtenerAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", CancellationToken.None));
    }

    // ---- intérprete ----

    [Fact]
    public void El_interprete_lee_el_json_aunque_venga_entre_texto_o_en_un_bloque_de_codigo()
    {
        var interpretacion = InterpreteDeRespuesta.Interpretar("""
            Aquí va:
            ```json
            {"Resumen": " Bien ", "secciones": [{"titulo": "Uno", "texto": "A"}, {"titulo": "Vacía", "texto": ""}, 3], "recomendaciones": ["R1", "", 7]}
            ```
            """);

        Assert.True(interpretacion.FormatoEsperado);
        Assert.Equal("Bien", interpretacion.Resumen);
        Assert.Equal(["Uno"], interpretacion.Secciones.Select(s => s.Titulo));
        Assert.Equal(["R1"], interpretacion.Recomendaciones);
        Assert.Equal("Bien\nUno\nA\nR1", interpretacion.TextoVisible);
    }

    [Fact]
    public void El_interprete_ignora_lo_que_no_tiene_el_tipo_esperado()
    {
        var interpretacion = InterpreteDeRespuesta.Interpretar(
            """{"resumen": "Bien", "secciones": {"a": 1}, "recomendaciones": "no es lista", "otra": [{"texto": "x"}]}""");
        var sinTitulo = InterpreteDeRespuesta.Interpretar("""{"resumen": "Bien", "secciones": [{"texto": "Solo texto"}, {"titulo": "Sin texto"}]}""");

        Assert.True(interpretacion.FormatoEsperado);
        Assert.Empty(interpretacion.Secciones);
        Assert.Empty(interpretacion.Recomendaciones);
        Assert.Equal(string.Empty, Assert.Single(sinTitulo.Secciones).Titulo);
    }

    [Fact]
    public void Un_resumen_que_no_es_texto_no_es_el_formato_pedido()
        => Assert.False(InterpreteDeRespuesta.Interpretar("""{"resumen": 5}""").FormatoEsperado);

    [Theory]
    [InlineData("Solo texto, sin JSON.")]
    [InlineData("{ esto no es json }")]
    [InlineData("""{"secciones": []}""")]
    [InlineData("""{"resumen": ""}""")]
    [InlineData("""["resumen"]""")]
    public void Sin_el_json_pedido_el_texto_entero_va_al_resumen(string texto)
    {
        var interpretacion = InterpreteDeRespuesta.Interpretar($"  {texto}  ");

        Assert.False(interpretacion.FormatoEsperado);
        Assert.Equal(texto, interpretacion.Resumen);
        Assert.Empty(interpretacion.Secciones);
        Assert.Empty(interpretacion.Recomendaciones);
    }
}
