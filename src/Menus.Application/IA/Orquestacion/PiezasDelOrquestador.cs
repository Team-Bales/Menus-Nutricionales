namespace Menus.Application.IA.Orquestacion;

// Las piezas que usa el ExplicadorIA (#330) y que implementan otros issues. El #330 las define con el contrato de IA
// y deja versiones provisionales en Provisionales/: cada issue reemplaza la suya sin tocar el orquestador.
//   IConstructorDePrompt y IAuditorDePrompt → #326 (DP-404)
//   IGeneradorDeterminista                   → #328 (Heily): ya es el definitivo, GeneradorDeterminista
//   ICacheDeRespuestasIA                     → #329 (eGovea31): ya es la definitiva, CacheDeRespuestasIA

/// <summary>
/// Arma el texto que ve el modelo (#326, contrato de IA §3 y §4): el único lugar que crea un <see cref="PromptIA"/>.
/// </summary>
internal interface IConstructorDePrompt
{
    /// <summary>
    /// Construye el prompt de la tarea con los bloques, en orden de prioridad, y la pregunta del nutricionista.
    /// </summary>
    /// <remarks>
    /// Aplica los topes <see cref="IAOptions.MaxBloques"/> y <see cref="IAOptions.MaxCaracteresDeContexto"/>: descarta
    /// los bloques de menor prioridad (los últimos) y lo avisa en <see cref="PromptConstruido.Advertencias"/>. El
    /// prompt de sistema restringe al modelo (§6.1) y le pide la respuesta en JSON con la forma de
    /// <see cref="RespuestaIADto"/> (decisión del #330).
    /// </remarks>
    /// <param name="tarea">La tarea.</param>
    /// <param name="bloques">Los bloques del caso, ya transformados, de mayor a menor prioridad.</param>
    /// <param name="pregunta">La pregunta libre del nutricionista, o <see langword="null"/>.</param>
    /// <returns>El prompt, los bloques que entraron y las advertencias.</returns>
    PromptConstruido Construir(TareaIA tarea, IReadOnlyList<BloqueDeContexto> bloques, string? pregunta);
}

/// <summary>El prompt armado, con los bloques que entraron y lo que se descartó.</summary>
/// <param name="Prompt">El prompt para el modelo.</param>
/// <param name="BloquesUsados">Los bloques que entraron: sus cifras son las que se verifican (§6).</param>
/// <param name="Advertencias">Los bloques descartados por los topes, por ejemplo.</param>
internal sealed record PromptConstruido(PromptIA Prompt, IReadOnlyList<BloqueDeContexto> BloquesUsados, IReadOnlyList<string> Advertencias);

/// <summary>
/// La red de seguridad antes de enviar (#326, contrato de IA §5.3): comprueba que el prompt no lleve un dato que no
/// puede salir del servidor.
/// </summary>
internal interface IAuditorDePrompt
{
    /// <summary>Revisa el prompt contra los datos reales del caso.</summary>
    /// <param name="prompt">El prompt armado.</param>
    /// <param name="caso">El caso, con los pacientes cuyos datos no pueden aparecer.</param>
    /// <exception cref="AsistenteIANoDisponibleException">
    /// Si el prompt contiene un <c>Guid</c>, el nombre, la sala o la edad exacta de un paciente del caso, o algo con
    /// forma de clave. El mensaje no repite el dato encontrado.
    /// </exception>
    void Auditar(PromptIA prompt, ContextoDeCaso caso);
}

/// <summary>
/// El camino sin modelo (#328, contrato de IA §7): la explicación de una valoración a partir de los bloques
/// <c>valoracion</c> y <c>aceptacion</c>. Es lo que ve el paciente y el respaldo de <see cref="TareaIA.ExplicarAnalisis"/>.
/// </summary>
internal interface IGeneradorDeterminista
{
    /// <summary>Explica la valoración con una plantilla, sin el modelo.</summary>
    /// <param name="bloques">Los bloques <c>valoracion</c> y <c>aceptacion</c> que haya; puede estar vacía.</param>
    /// <returns>La respuesta, con <see cref="RespuestaIADto.GeneradoPorIA"/> en <see langword="false"/>.</returns>
    RespuestaIADto Explicar(IReadOnlyList<BloqueDeContexto> bloques);
}

/// <summary>Cómo se generó una respuesta, para la clave de la caché (§9).</summary>
internal enum ModoDeRespuesta
{
    /// <summary>Con la plantilla del generador determinista.</summary>
    Determinista,

    /// <summary>Con el modelo.</summary>
    Llm,
}

/// <summary>
/// La caché de respuestas (#329, contrato de IA §9). Un fallo de la caché nunca impide responder.
/// </summary>
/// <remarks>
/// Recibe el texto de entrada y no la clave: la clave (<c>ia:{tarea}:{modo}:{VersionDePrompt}:{sha256(entrada)}</c>)
/// la arma la implementación, así que nunca lleva un identificador. Para <see cref="ModoDeRespuesta.Llm"/>, la
/// entrada es el prompt final; para <see cref="ModoDeRespuesta.Determinista"/>, los resúmenes de los bloques. El
/// orquestador no la usa cuando hay una pregunta libre.
/// </remarks>
internal interface ICacheDeRespuestasIA
{
    /// <summary>La respuesta guardada para esa entrada, o <see langword="null"/>.</summary>
    /// <param name="tarea">La tarea.</param>
    /// <param name="modo">Cómo se generó.</param>
    /// <param name="entrada">El texto de entrada.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task<RespuestaIADto?> ObtenerAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, CancellationToken ct);

    /// <summary>Guarda la respuesta ya verificada; nunca el prompt.</summary>
    /// <param name="tarea">La tarea.</param>
    /// <param name="modo">Cómo se generó.</param>
    /// <param name="entrada">El texto de entrada.</param>
    /// <param name="respuesta">La respuesta.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task GuardarAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, RespuestaIADto respuesta, CancellationToken ct);
}
