using Menus.Application.IA;
using Menus.Application.IA.Orquestacion;
using Microsoft.Extensions.Options;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas del constructor de prompt definitivo (#326, <see cref="ConstructorDePrompt"/>): topes, orden,
/// advertencias, pregunta, versión y restricciones del prompt de sistema.
/// </summary>
public sealed class ConstructorDePromptTests
{
    private static BloqueDeContexto Bloque(string fuente, string resumen) => new(fuente, 1, resumen, null);

    [Fact]
    public void Rechaza_bloques_nulo()
        => Assert.Throws<ArgumentNullException>(() => Constructor().Construir(TareaIA.ExplicarAnalisis, null!, null));

    [Fact]
    public void Preserva_el_orden_recibido_como_prioridad_y_devuelve_exactamente_los_usados()
    {
        var bloques = new[] { Bloque("valoracion", "v"), Bloque("aceptacion", "a"), Bloque("ficha", "f") };
        var construido = Constructor(maxBloques: 10).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        Assert.Equal(["valoracion", "aceptacion", "ficha"], construido.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal("Datos del caso:\n[valoracion] v\n[aceptacion] a\n[ficha] f", construido.Prompt.Usuario);
        Assert.Empty(construido.Advertencias);
    }

    [Fact]
    public void MaxBloques_descarta_los_de_menor_prioridad_y_avisa_por_fuente()
    {
        var bloques = new[] { Bloque("valoracion", "v"), Bloque("aceptacion", "a"), Bloque("ficha", "f") };
        var construido = Constructor(maxBloques: 2).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        Assert.Equal(["valoracion", "aceptacion"], construido.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal(["Se dejó fuera la fuente «ficha» por el tope de bloques."], construido.Advertencias);
    }

    [Fact]
    public void MaxCaracteresDeContexto_suma_solo_los_resumen_y_descarta_el_que_se_pasa()
    {
        var bloques = new[]
        {
            Bloque("valoracion", new string('a', 30)),
            Bloque("aceptacion", new string('b', 30)),
            Bloque("ficha", "c"),
        };
        var construido = Constructor(maxCaracteres: 60).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        // 30 + 30 = 60 cabe justo; la ficha no entra por el tope de texto.
        Assert.Equal(["valoracion", "aceptacion"], construido.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal(["Se dejó fuera la fuente «ficha» por el tope de texto."], construido.Advertencias);
    }

    [Fact]
    public void Bloque_individual_mayor_al_tope_de_caracteres_se_descarta_y_avisa()
    {
        var bloques = new[] { Bloque("valoracion", new string('a', 100)), Bloque("aceptacion", "a") };
        var construido = Constructor(maxCaracteres: 50).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        Assert.Equal(["aceptacion"], construido.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal(["Se dejó fuera la fuente «valoracion» por el tope de texto."], construido.Advertencias);
    }

    [Fact]
    public void Pregunta_nula_o_blanca_no_se_anexa()
    {
        var bloques = new[] { Bloque("valoracion", "v") };
        var nula = Constructor().Construir(TareaIA.ExplicarAnalisis, bloques, null);
        var blanca = Constructor().Construir(TareaIA.ExplicarAnalisis, bloques, "   ");

        Assert.Equal("Datos del caso:\n[valoracion] v", nula.Prompt.Usuario);
        Assert.Equal("Datos del caso:\n[valoracion] v", blanca.Prompt.Usuario);
    }

    [Fact]
    public void Pregunta_no_blanca_se_anexa_recortada()
    {
        var construido = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "v")], "  ¿Y el almuerzo?  ");

        Assert.EndsWith("\nPregunta del nutricionista: ¿Y el almuerzo?", construido.Prompt.Usuario);
    }

    [Fact]
    public void Incluye_version_de_prompt_y_restricciones_comunes()
    {
        var construido = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena (4 de 5).")], null);

        Assert.Contains("(Instrucciones, versión v1.)", construido.Prompt.Sistema);
        Assert.Contains("Usa solo los datos de los bloques que se te dan: no inventes cifras ni datos, y no diagnostiques.", construido.Prompt.Sistema);
        Assert.Contains("no diagnostiques", construido.Prompt.Sistema);
        Assert.Contains("«a confirmar por el nutricionista»", construido.Prompt.Sistema);
    }

    [Theory]
    [InlineData(TareaIA.ExplicarAnalisis)]
    [InlineData(TareaIA.SugerirAcciones)]
    [InlineData(TareaIA.GuionParaPaciente)]
    public void Pide_respuesta_en_json_con_la_forma_de_respuesta(TareaIA tarea)
    {
        var construido = Constructor().Construir(tarea, [Bloque("valoracion", "v")], null);

        Assert.Contains("Responde solo con un objeto JSON", construido.Prompt.Sistema);
        Assert.Contains("\"resumen\"", construido.Prompt.Sistema);
        Assert.Contains("\"secciones\"", construido.Prompt.Sistema);
        Assert.Contains("\"recomendaciones\"", construido.Prompt.Sistema);
    }

    [Theory]
    [InlineData(TareaIA.ExplicarAnalisis, "Tarea: explica en lenguaje natural el análisis de esta valoración.")]
    [InlineData(TareaIA.SugerirAcciones, "Tarea: propone acciones concretas como borradores en «recomendaciones», cada una «a confirmar por el nutricionista».")]
    [InlineData(TareaIA.GuionParaPaciente, "Tarea: escribe un guion en lenguaje llano, sin términos técnicos")]
    public void Instruccion_especifica_por_tarea(TareaIA tarea, string espera)
    {
        var construido = Constructor().Construir(tarea, [Bloque("valoracion", "v")], null);
        Assert.Contains(espera, construido.Prompt.Sistema);
    }

    [Fact]
    public void Guion_para_paciente_usa_lenguaje_llano()
    {
        var construido = Constructor().Construir(TareaIA.GuionParaPaciente, [Bloque("valoracion", "v")], null);
        Assert.Contains("lenguaje llano", construido.Prompt.Sistema);
    }

    [Fact]
    public void Descarca_todos_los_bloques_sobrantes_al_pasar_el_tope_de_bloques()
    {
        var bloques = new[] { Bloque("valoracion", "v"), Bloque("aceptacion", "a"), Bloque("ficha", "f") };
        var construido = Constructor(maxBloques: 1).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        Assert.Equal(["valoracion"], construido.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal(
        [
            "Se dejó fuera la fuente «aceptacion» por el tope de bloques.",
            "Se dejó fuera la fuente «ficha» por el tope de bloques.",
        ],
        construido.Advertencias);
    }

    [Fact]
    public void Un_bloque_demasiado_grande_no_impide_que_quepan_los_siguientes()
    {
        var bloques = new[]
        {
            Bloque("valoracion", new string('a', 50)),
            Bloque("aceptacion", "b"),
        };
        var construido = Constructor(maxCaracteres: 40).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        // El bloque grande se descarta por el tope de texto, pero se sigue probando el siguiente.
        Assert.Equal(["aceptacion"], construido.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal(["Se dejó fuera la fuente «valoracion» por el tope de texto."], construido.Advertencias);
        Assert.Equal("Datos del caso:\n[aceptacion] b", construido.Prompt.Usuario);
    }

    private static ConstructorDePrompt Constructor(int maxBloques = 4, int maxCaracteres = 6000)
        => new(Options.Create(new IAOptions { MaxBloques = maxBloques, MaxCaracteresDeContexto = maxCaracteres }));
}
