using Menus.Application.Inicio;
using Menus.Application.Tests.Catalogo.Dietas;

namespace Menus.Application.Tests.Inicio;

/// <summary>
/// Falso de <see cref="IConsultaDePendientesDeAdmin"/> sobre el banco en memoria: aplica los mismos filtros que la
/// consulta real. Lo que la consulta traduce a SQL lo prueba la integración con PostgreSQL.
/// </summary>
internal sealed class ConsultaDePendientesDeAdminFalsa(BancoDeDietasFalso banco) : IConsultaDePendientesDeAdmin
{
    public Task<IReadOnlyList<ReferenciaDePendiente>> PacientesSinDietaAsync(CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ReferenciaDePendiente>>(
            [.. banco.Pacientes.Where(p => p.Dietas.Count == 0).Select(p => new ReferenciaDePendiente(p.Id, p.Nombre))]);

    public Task<IReadOnlyList<ReferenciaDePendiente>> NutricionistasSinDietasAsync(CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ReferenciaDePendiente>>(
            [.. banco.Nutricionistas.Where(n => n.DietasAutorizadas.Count == 0).Select(n => new ReferenciaDePendiente(n.Id, n.Nombre))]);

    public Task<IReadOnlyList<ReferenciaDePendiente>> DietasSinMenusAsync(CancellationToken ct)
    {
        var conMenus = banco.Menus.Select(m => m.DietaId).ToHashSet();
        return Task.FromResult<IReadOnlyList<ReferenciaDePendiente>>(
            [.. banco.Dietas.Where(d => !conMenus.Contains(d.Id)).Select(d => new ReferenciaDePendiente(d.Id, d.Nombre))]);
    }
}
