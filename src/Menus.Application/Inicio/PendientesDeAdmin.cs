using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Inicio;

/// <summary>
/// Pendientes del Admin (#510): lo que le falta al catálogo para funcionar. Pacientes ingresados sin dieta,
/// nutricionistas sin dietas autorizadas y dietas sin menús. No tienen fecha propia: se fechan al calcularlos.
/// </summary>
internal sealed class PendientesDeAdmin(
    IPacienteRepository pacientes,
    INutricionistaRepository nutricionistas,
    IDietaRepository dietas,
    IMenuRepository menus)
{
    /// <summary>Calcula los pendientes, sin ordenar.</summary>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<IReadOnlyList<PendienteDto>> CalcularAsync(CancellationToken ct)
    {
        var ahora = DateTime.UtcNow;
        var pendientes = new List<PendienteDto>();

        foreach (var paciente in (await pacientes.ListAsync(ct)).Where(p => p.Dietas.Count == 0))
        {
            pendientes.Add(new(
                TiposDePendiente.PacienteSinDieta, paciente.Id, null,
                $"{paciente.Nombre} no está inscrito en ninguna dieta", "Inscribirlo en una dieta", ahora));
        }

        foreach (var nutricionista in (await nutricionistas.ListAsync(ct)).Where(n => n.DietasAutorizadas.Count == 0))
        {
            pendientes.Add(new(
                TiposDePendiente.NutricionistaSinDietas, nutricionista.Id, null,
                $"{nutricionista.Nombre} no está autorizado para ninguna dieta", "Autorizarlo en una dieta", ahora));
        }

        var dietasConMenus = (await menus.ListAsync(ct)).Select(m => m.DietaId).ToHashSet();
        foreach (var dieta in (await dietas.ListAsync(ct)).Where(d => !dietasConMenus.Contains(d.Id)))
        {
            pendientes.Add(new(
                TiposDePendiente.DietaSinMenus, dieta.Id, null,
                $"La dieta {dieta.Nombre} no tiene menús", "Todavía no tiene ningún menú", ahora));
        }

        return pendientes;
    }
}
