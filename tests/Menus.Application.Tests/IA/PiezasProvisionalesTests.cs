using Menus.Application.IA;
using Menus.Application.IA.Orquestacion;
using Menus.Application.IA.Orquestacion.Provisionales;
using Microsoft.Extensions.Options;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas de las piezas provisionales del orquestador (#330), hasta el #326, el #328 y el #329, y del intérprete de la
/// respuesta del modelo.
/// </summary>
public sealed class PiezasProvisionalesTests
{
    private static readonly PacienteSnapshot Paciente = new() { Id = Guid.NewGuid(), Nombre = "Juan Pérez", Edad = 34, SalaId = Guid.NewGuid() };

    private static ContextoDeCaso Caso => new([Paciente], new DateOnly(2026, 11, 22));

    private static BloqueDeContexto Bloque(string fuente, string resumen) => new(fuente, 1, resumen, null);

    // ---- constructor ----

    [Fact]
    public void El_constructor_restringe_al_modelo_y_pide_el_json()
    {
        var prompt = Constructor().Construir(TareaIA.SugerirAcciones, [Bloque("valoracion", "Buena (4 de 5).")], null).Prompt;

        Assert.Contains("no inventes cifras", prompt.Sistema);
        Assert.Contains("no diagnostiques", prompt.Sistema);
        Assert.Contains("«a confirmar por el nutricionista»", prompt.Sistema);
        Assert.Contains("\"recomendaciones\"", prompt.Sistema);
        Assert.Contains("versión v1", prompt.Sistema);
        Assert.Equal("Datos del caso:\n[valoracion] Buena (4 de 5).", prompt.Usuario);
    }

    [Fact]
    public void El_constructor_deja_fuera_los_bloques_que_pasan_los_topes_y_lo_avisa()
    {
        var bloques = new[] { Bloque("valoracion", new string('a', 30)), Bloque("aceptacion", new string('b', 30)), Bloque("ficha", "c") };

        var porCantidad = Constructor(maxBloques: 2).Construir(TareaIA.ExplicarAnalisis, bloques, null);
        var porTexto = Constructor(maxCaracteres: 40).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        Assert.Equal(["valoracion", "aceptacion"], porCantidad.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal("Se dejó fuera la fuente «ficha» por el tope de bloques.", Assert.Single(porCantidad.Advertencias));

        // Con 40 caracteres, la aceptación no entra, pero la ficha, más corta, sí.
        Assert.Equal(["valoracion", "ficha"], porTexto.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal("Se dejó fuera la fuente «aceptacion» por el tope de texto.", Assert.Single(porTexto.Advertencias));
    }

    // ---- auditor ----

    [Theory]
    [InlineData("Paciente 3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    [InlineData("El caso de juan pérez")]
    [InlineData("Tiene 34 años")]
    [InlineData("usa la clave sk-abcdef1234567890")]
    [InlineData("Authorization: Bearer abc")]
    public void El_auditor_aborta_sin_repetir_el_dato(string usuario)
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", usuario)], null).Prompt;

        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePromptProvisional().Auditar(prompt, Caso));

        Assert.Equal(AuditorDePromptProvisional.Mensaje, error.Message);
    }

    [Fact]
    public void El_auditor_deja_pasar_un_caso_limpio_aunque_el_numero_de_la_edad_sea_una_cifra()
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("aceptacion", "Aceptó 34 de 50 ítems; 134 años no es una edad.")], null).Prompt;

        new AuditorDePromptProvisional().Auditar(prompt, Caso);
    }

    // ---- determinista y caché ----

    [Fact]
    public void El_determinista_junta_los_resumenes_o_dice_que_no_hay_datos()
    {
        var generador = new GeneradorDeterministaProvisional();

        var conDatos = generador.Explicar([Bloque("valoracion", "Buena (4 de 5)."), Bloque("aceptacion", "Aceptó 4 de 7.")]);
        var sinDatos = generador.Explicar([]);

        Assert.Equal("Buena (4 de 5). Aceptó 4 de 7.", conDatos.Resumen);
        Assert.Equal(["valoracion", "aceptacion"], conDatos.FuentesUsadas);
        Assert.False(conDatos.GeneradoPorIA);
        Assert.Equal(GeneradorDeterministaProvisional.SinDatos, sinDatos.Resumen);
    }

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

    [Fact]
    public void El_auditor_no_busca_un_nombre_vacio()
    {
        var sinNombre = new ContextoDeCaso([Paciente with { Nombre = " " }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena (4 de 5).")], null).Prompt;

        new AuditorDePromptProvisional().Auditar(prompt, sinNombre);
    }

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

    private static ConstructorDePromptProvisional Constructor(int maxBloques = 4, int maxCaracteres = 6000)
        => new(Options.Create(new IAOptions { MaxBloques = maxBloques, MaxCaracteresDeContexto = maxCaracteres }));
}
