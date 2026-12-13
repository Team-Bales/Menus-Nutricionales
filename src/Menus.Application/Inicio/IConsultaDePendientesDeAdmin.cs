namespace Menus.Application.Inicio;

/// <summary>
/// Consulta de lectura de la cola del Admin (#510): lo que le falta al catálogo para funcionar. Cada filtro se
/// resuelve en la base de datos y devuelve solo lo pendiente (id y nombre): los repositorios no cargan las
/// colecciones al listar, así que filtrarlas en memoria vería todas vacías, y traer todo el catálogo en cada
/// visita al inicio sería un coste que no hace falta pagar.
/// </summary>
public interface IConsultaDePendientesDeAdmin
{
    /// <summary>Pacientes que no están inscritos en ninguna dieta, por nombre.</summary>
    /// <param name="ct">Token de cancelación.</param>
    Task<IReadOnlyList<ReferenciaDePendiente>> PacientesSinDietaAsync(CancellationToken ct);

    /// <summary>Nutricionistas que no están autorizados para ninguna dieta, por nombre.</summary>
    /// <param name="ct">Token de cancelación.</param>
    Task<IReadOnlyList<ReferenciaDePendiente>> NutricionistasSinDietasAsync(CancellationToken ct);

    /// <summary>Dietas que todavía no tienen ningún menú, por nombre.</summary>
    /// <param name="ct">Token de cancelación.</param>
    Task<IReadOnlyList<ReferenciaDePendiente>> DietasSinMenusAsync(CancellationToken ct);
}

/// <summary>Una entidad pendiente de atender: su identificador y el nombre con el que se muestra.</summary>
/// <param name="Id">Identificador de la entidad.</param>
/// <param name="Nombre">Nombre de la entidad.</param>
public sealed record ReferenciaDePendiente(Guid Id, string Nombre);
