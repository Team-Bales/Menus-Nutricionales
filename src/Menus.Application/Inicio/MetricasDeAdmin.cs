using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Inicio;

/// <summary>Totales del sistema para el Admin: catálogo, personas y salas (#511).</summary>
internal sealed class MetricasDeAdmin(
    IAlimentoRepository alimentos,
    IPlatoRepository platos,
    IDietaRepository dietas,
    INutricionistaRepository nutricionistas,
    ISalaRepository salas,
    IPacienteRepository pacientes)
{
    /// <summary>Calcula las métricas, en el orden en que se muestran.</summary>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<IReadOnlyList<MetricaDeInicioDto>> CalcularAsync(CancellationToken ct)
    {
        // Una sola fila por búsqueda: solo interesa el total.
        var (_, totalAlimentos) = await alimentos.BuscarAsync(null, null, null, 1, 1, ct);
        var (_, totalPlatos) = await platos.BuscarAsync(null, null, null, 1, 1, ct);
        var (_, totalDietas) = await dietas.BuscarAsync(null, 1, 1, ct);
        var (_, totalPacientes) = await pacientes.BuscarAsync(null, null, 1, 1, ct);
        var totalNutricionistas = (await nutricionistas.ListAsync(ct)).Count;
        var totalSalas = (await salas.ListAsync(ct)).Count;

        return
        [
            new("alimentos", "Alimentos", totalAlimentos),
            new("platos", "Platos", totalPlatos),
            new("dietas", "Dietas", totalDietas),
            new("nutricionistas", "Nutricionistas", totalNutricionistas),
            new("salas", "Salas", totalSalas),
            new("pacientes", "Pacientes", totalPacientes),
        ];
    }
}
