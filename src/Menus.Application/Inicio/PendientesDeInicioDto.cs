namespace Menus.Application.Inicio;

/// <summary>La cola de pendientes del inicio (#512).</summary>
/// <param name="Total">Cuántos pendientes hay en total, aunque la lista esté recortada.</param>
/// <param name="Elementos">Los más recientes primero, hasta un máximo.</param>
public sealed record PendientesDeInicioDto(int Total, IReadOnlyList<PendienteDto> Elementos);

/// <summary>Un pendiente de la cola: algo que espera la atención de quien entra.</summary>
/// <param name="Tipo">Qué es (<see cref="TiposDePendiente"/>); decide a qué pantalla lleva.</param>
/// <param name="Id">Identificador de lo pendiente (la revalorización, el menú o la valoración).</param>
/// <param name="ReferenciaId">Identificador relacionado para armar el enlace (el paciente), si hace falta.</param>
/// <param name="Titulo">Frase que se muestra.</param>
/// <param name="Detalle">Dato adicional, si lo hay.</param>
/// <param name="Fecha">Cuándo ocurrió (UTC); ordena la cola.</param>
public sealed record PendienteDto(
    string Tipo, Guid Id, Guid? ReferenciaId, string Titulo, string? Detalle, DateTime Fecha);

/// <summary>Los tipos de pendiente que conoce el inicio.</summary>
public static class TiposDePendiente
{
    /// <summary>Una revalorización que un paciente le pidió al nutricionista.</summary>
    public const string Revalorizacion = "revalorizacion";

    /// <summary>Un menú de una dieta del jefe de nutrición que todavía no tiene dictamen.</summary>
    public const string MenuPorDictaminar = "menu-por-dictaminar";

    /// <summary>Una valoración nueva de un paciente de las dietas del nutricionista.</summary>
    public const string ValoracionDePaciente = "valoracion-de-paciente";

    /// <summary>Una valoración nueva del propio paciente.</summary>
    public const string ValoracionPropia = "valoracion-propia";

    /// <summary>Un paciente ingresado que todavía no está inscrito en ninguna dieta (para el Admin).</summary>
    public const string PacienteSinDieta = "paciente-sin-dieta";

    /// <summary>Un nutricionista que no tiene ninguna dieta autorizada (para el Admin).</summary>
    public const string NutricionistaSinDietas = "nutricionista-sin-dietas";

    /// <summary>Una dieta que todavía no tiene menús (para el Admin).</summary>
    public const string DietaSinMenus = "dieta-sin-menus";
}
