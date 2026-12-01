namespace Menus.Client.Valoraciones;

/// <summary>Una categoría del nomenclador de resultados nutricionales (RD-14), de «Muy mala» (1) a «Excelente» (5).</summary>
/// <param name="Id">Identificador de la categoría.</param>
/// <param name="Nombre">Nombre de la categoría.</param>
/// <param name="Valor">Valor numérico, de 1 a 5.</param>
public sealed record ResultadoNutricional(Guid Id, string Nombre, int Valor)
{
    /// <summary>Texto con el que se muestra, p. ej. «Buena (4)».</summary>
    public string Texto => $"{Nombre} ({Valor})";
}

/// <summary>Una valoración nutricional, tal como la devuelve la API (#391).</summary>
/// <param name="Id">Identificador de la valoración.</param>
/// <param name="MenuId">Menú de la asignación valorada.</param>
/// <param name="PacienteId">Paciente valorado.</param>
/// <param name="NutricionistaId">Nutricionista que la emitió.</param>
/// <param name="Resultado">Resultado nutricional.</param>
/// <param name="FechaValoracion">Instante en que se emitió, en UTC.</param>
/// <param name="NombreNutricionista">Nombre del nutricionista que la emitió.</param>
/// <param name="NombrePaciente">Nombre del paciente valorado.</param>
public sealed record Valoracion(
    Guid Id,
    Guid MenuId,
    Guid PacienteId,
    Guid NutricionistaId,
    ResultadoNutricional Resultado,
    DateTime FechaValoracion,
    string NombreNutricionista,
    string NombrePaciente);
