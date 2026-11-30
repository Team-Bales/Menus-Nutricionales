namespace Menus.Client.AsistenteIA;

/// <summary>Tarea que el nutricionista solicita al asistente, según el contrato de IA.</summary>
public enum TareaDeIA
{
    /// <summary>Explica una valoración o análisis en lenguaje natural.</summary>
    ExplicarAnalisis,

    /// <summary>Propone borradores de recomendaciones para el nutricionista.</summary>
    SugerirAcciones,

    /// <summary>Prepara un guion en lenguaje claro para el paciente.</summary>
    GuionParaPaciente,
}

/// <summary>Solicitud que la pestaña de IA envía para una valoración concreta.</summary>
/// <param name="Tarea">Tipo de asistencia solicitado.</param>
/// <param name="ValoracionId">Identificador de la valoración que aporta el caso.</param>
/// <param name="Bloques">
/// Fuentes de contexto seleccionadas por el nutricionista. Si no elige ninguna, no se envían y la API usa las de la
/// tarea (contrato de IA, §4).
/// </param>
/// <param name="Pregunta">Pregunta libre opcional, no permitida para <see cref="TareaDeIA.GuionParaPaciente"/>.</param>
public sealed record SolicitudDeIA(TareaDeIA Tarea, Guid ValoracionId, IReadOnlyList<string> Bloques, string? Pregunta);

/// <summary>Sección con título y texto de una respuesta del asistente.</summary>
/// <param name="Titulo">Título visible de la sección.</param>
/// <param name="Texto">Contenido de la sección.</param>
public sealed record SeccionDeIA(string Titulo, string Texto);

/// <summary>Respuesta segura que devuelve el contrato de IA a la interfaz.</summary>
/// <param name="Resumen">Resumen ejecutivo de la respuesta.</param>
/// <param name="Secciones">Secciones o pasos del guion.</param>
/// <param name="Recomendaciones">Borradores de recomendación.</param>
/// <param name="Advertencias">Limitaciones o advertencias del resultado.</param>
/// <param name="FuentesUsadas">Bloques de contexto que efectivamente se usaron.</param>
/// <param name="GeneradoPorIA">Indica si el texto procede del modelo o de una plantilla determinista.</param>
public sealed record RespuestaDeIA(
    string Resumen,
    IReadOnlyList<SeccionDeIA> Secciones,
    IReadOnlyList<string> Recomendaciones,
    IReadOnlyList<string> Advertencias,
    IReadOnlyList<string> FuentesUsadas,
    bool GeneradoPorIA);

/// <summary>Resultado nutricional de una valoración, como lo devuelve la API.</summary>
/// <param name="Id">Identificador del resultado.</param>
/// <param name="Nombre">Nombre del resultado («Buena», «Mala»…).</param>
/// <param name="Valor">Valor de 1 a 5.</param>
public sealed record ResultadoDeValoracion(Guid Id, string Nombre, int Valor);

/// <summary>Una valoración del paciente, para elegirla en la pestaña de IA (#332).</summary>
/// <param name="Id">Identificador de la valoración.</param>
/// <param name="MenuId">Menú valorado.</param>
/// <param name="Resultado">Resultado nutricional.</param>
/// <param name="FechaValoracion">Fecha de la valoración, en UTC.</param>
public sealed record ValoracionDelPaciente(Guid Id, Guid MenuId, ResultadoDeValoracion Resultado, DateTime FechaValoracion);

/// <summary>Una fuente de contexto que el nutricionista puede elegir (contrato de IA, §4).</summary>
/// <param name="Clave">Nombre de la fuente en la API.</param>
/// <param name="Nombre">Nombre visible.</param>
/// <param name="Detalle">Qué aporta.</param>
public sealed record FuenteDeContexto(string Clave, string Nombre, string Detalle)
{
    /// <summary>
    /// Las fuentes que hay en la API (#325, #335, #336, #382), en el orden en que se muestran. Si se agrega un proveedor,
    /// se agrega aquí: la API no las lista, y el contrato HTTP (§11.1) no prevé descubrirlas.
    /// </summary>
    public static IReadOnlyList<FuenteDeContexto> Todas { get; } =
    [
        new("valoracion", "Valoración", "Resultado nutricional y dieta del menú"),
        new("aceptacion", "Aceptación", "Lo que el paciente aceptó y rechazó del menú"),
        new("ficha", "Ficha nutricional", "Nutrientes, alérgenos y preparación de los ítems"),
        new("menu", "Menú", "Composición del menú valorado"),
        new("dieta", "Dieta", "Grupos, restricciones e ítems compatibles"),
        new("reporte-1", "Menús automáticos", "Los menús generados automáticamente en la dieta"),
        new("reporte-2", "Alimentos más usados", "Los alimentos más usados en la dieta"),
        new("reporte-3", "Dictamen del menú", "El dictamen y su revisor"),
        new("reporte-4", "Desempeño del menú", "La aceptación de todos los pacientes del menú"),
        new("reporte-5", "Composición de la dieta", "Distribución de la dieta y criterios del menú"),
        new("reporte-6", "Correlación y revalorizaciones", "Spearman, rechazos y revalorizaciones del paciente"),
    ];
}
