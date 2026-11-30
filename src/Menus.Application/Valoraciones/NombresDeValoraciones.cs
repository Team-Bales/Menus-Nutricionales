using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;

namespace Menus.Application.Valoraciones;

/// <summary>
/// Busca el nombre del nutricionista y del paciente de cada valoración, para que la interfaz los muestre sin pedirlos
/// aparte: un nutricionista no puede consultar a los demás nutricionistas (<c>GET api/nutricionistas</c> es del
/// Admin), así que sin esto solo vería identificadores (#391).
/// </summary>
/// <param name="nutricionistas">Repositorio de nutricionistas.</param>
/// <param name="pacientes">Repositorio de pacientes.</param>
internal sealed class NombresDeValoraciones(INutricionistaRepository nutricionistas, IPacienteRepository pacientes)
{
    /// <summary>
    /// Convierte las valoraciones en DTO con los nombres. Busca una sola vez a cada nutricionista y a cada paciente.
    /// Las claves foráneas impiden que falten; si aun así no se encuentran, el nombre queda vacío.
    /// </summary>
    /// <param name="valoraciones">Valoraciones del dominio, en el orden en que se devolverán.</param>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<List<ValoracionDto>> ConNombresAsync(
        IReadOnlyList<ValoracionNutricional> valoraciones, CancellationToken ct)
    {
        var deNutricionistas = new Dictionary<Guid, string>();
        foreach (var id in valoraciones.Select(v => v.NutricionistaId).Distinct())
        {
            deNutricionistas[id] = (await nutricionistas.GetByIdAsync(id, ct))?.Nombre ?? string.Empty;
        }

        var dePacientes = new Dictionary<Guid, string>();
        foreach (var id in valoraciones.Select(v => v.PacienteId).Distinct())
        {
            dePacientes[id] = (await pacientes.GetByIdAsync(id, ct))?.Nombre ?? string.Empty;
        }

        return [.. valoraciones.Select(v => ValoracionDto.Desde(v, deNutricionistas[v.NutricionistaId], dePacientes[v.PacienteId]))];
    }

    /// <summary>Convierte una valoración en su DTO con los nombres.</summary>
    /// <param name="valoracion">Valoración del dominio.</param>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<ValoracionDto> ConNombresAsync(ValoracionNutricional valoracion, CancellationToken ct)
        => (await ConNombresAsync([valoracion], ct))[0];
}
