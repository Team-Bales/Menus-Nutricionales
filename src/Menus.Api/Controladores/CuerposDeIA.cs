namespace Menus.Api.Controladores;

/// <summary>Cuerpo de <c>POST /api/ia/consultas</c>: la tarea de IA que solicita el nutricionista.</summary>
/// <param name="Tarea">
/// Texto deliberadamente: <c>"ExplicarAnalisis"</c>, <c>"SugerirAcciones"</c> o <c>"GuionParaPaciente"</c>.
/// Cualquier otro valor, vacío o ausente lanza <see cref="Menus.Domain.Excepciones.DatoInvalidoException"/> para 422.
/// </param>
/// <param name="ValoracionId">Identificador de la valoración que identifica el caso.</param>
/// <param name="Bloques">
/// Fuentes elegidas (p. ej. <c>"valoracion"</c>, <c>"aceptacion"</c>, <c>"ficha"</c>).
/// Omitido o vacío: se usan los valores por defecto de la tarea (contrato §4).
/// </param>
/// <param name="Pregunta">
/// Pregunta libre del nutricionista. Solo admite <c>ExplicarAnalisis</c> y <c>SugerirAcciones</c>;
/// con <c>GuionParaPaciente</c> da 422. Máximo 500 caracteres.
/// </param>
public sealed record CuerpoDeConsultaIA(
    string? Tarea,
    Guid ValoracionId,
    IReadOnlyList<string>? Bloques,
    string? Pregunta);
