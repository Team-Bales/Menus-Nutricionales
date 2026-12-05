using System.Text;
using Microsoft.Extensions.Options;

namespace Menus.Application.IA.Orquestacion;

/// <summary>
/// Implementación definitiva de <see cref="IConstructorDePrompt"/> (#326): el único lugar que arma el
/// <see cref="PromptIA"/> que ve el modelo, a partir de <see cref="TareaIA"/>, los bloques ya transformados y la
/// <c>Pregunta</c> opcional del nutricionista (contrato de IA §3 y §4).
/// </summary>
/// <remarks>
/// <para>
/// El prompt de sistema sigue el §6: usar solo los datos dados, no inventar cifras, no diagnosticar y marcar como
/// «a confirmar por el nutricionista» lo que sea una sugerencia. Pide la respuesta en JSON con la forma de
/// <see cref="RespuestaIADto"/> e incluye <see cref="IAOptions.VersionDePrompt"/>.
/// </para>
/// <para>
/// Los bloques llegan en orden de prioridad (el primero es el más prioritario). Si hay más de
/// <see cref="IAOptions.MaxBloques"/>, o si sumando el <see cref="BloqueDeContexto.Resumen"/> de un bloque se pasa de
/// <see cref="IAOptions.MaxCaracteresDeContexto"/>, se descarta ese y los siguientes y se avisa en
/// <see cref="PromptConstruido.Advertencias"/>, una advertencia por fuente descartada.
/// </para>
/// </remarks>
/// <param name="opciones">Opciones de IA: los topes y la versión del prompt.</param>
internal sealed class ConstructorDePrompt(IOptions<IAOptions> opciones) : IConstructorDePrompt
{
    private const string Formato =
        "Responde solo con un objeto JSON con esta forma: "
        + "{\"resumen\": \"…\", \"secciones\": [{\"titulo\": \"…\", \"texto\": \"…\"}], \"recomendaciones\": [\"…\"]}.";

    /// <inheritdoc />
    public PromptConstruido Construir(TareaIA tarea, IReadOnlyList<BloqueDeContexto> bloques, string? pregunta)
    {
        ArgumentNullException.ThrowIfNull(bloques);
        var opcionesActuales = opciones.Value;

        var usados = new List<BloqueDeContexto>();
        var advertencias = new List<string>();
        var caracteres = 0;
        foreach (var bloque in bloques)
        {
            if (usados.Count >= opcionesActuales.MaxBloques)
            {
                advertencias.Add($"Se dejó fuera la fuente «{bloque.Fuente}» por el tope de bloques.");
                continue;
            }

            if (caracteres + bloque.Resumen.Length > opcionesActuales.MaxCaracteresDeContexto)
            {
                advertencias.Add($"Se dejó fuera la fuente «{bloque.Fuente}» por el tope de texto.");
                continue;
            }

            usados.Add(bloque);
            caracteres += bloque.Resumen.Length;
        }

        var sistema = string.Join(
            ' ',
            "Eres un asistente para los nutricionistas de un hospital. Responde en español.",
            "Usa solo los datos de los bloques que se te dan: no inventes cifras ni datos, y no diagnostiques.",
            "Marca como «a confirmar por el nutricionista» todo lo que sea una sugerencia.",
            Instruccion(tarea),
            Formato,
            $"(Instrucciones, versión {opcionesActuales.VersionDePrompt}.)");

        var usuario = new StringBuilder("Datos del caso:");
        foreach (var bloque in usados)
        {
            usuario.Append('\n').Append('[').Append(bloque.Fuente).Append("] ").Append(bloque.Resumen);
        }

        if (!string.IsNullOrWhiteSpace(pregunta))
        {
            usuario.Append("\nPregunta del nutricionista: ").Append(pregunta.Trim());
        }

        return new PromptConstruido(new PromptIA(sistema, usuario.ToString()), usados, advertencias);
    }

    private static string Instruccion(TareaIA tarea) => tarea switch
    {
        TareaIA.SugerirAcciones =>
            "Tarea: propone acciones concretas como borradores en «recomendaciones», cada una «a confirmar por el nutricionista».",
        TareaIA.GuionParaPaciente =>
            "Tarea: escribe un guion en lenguaje llano, sin términos técnicos, para que un nutricionista explique el caso "
            + "al paciente. Cada paso del guion es una sección.",
        _ => "Tarea: explica en lenguaje natural el análisis de esta valoración.",
    };
}
