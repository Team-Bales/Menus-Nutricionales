using Menus.Application.Comun;
using Menus.Application.GestionDeMenus;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Valoraciones.ListarValoracionesPorPaciente;

/// <summary>
/// Comprueba que el paciente exista y devuelve sus valoraciones: las más recientes, servidas desde Redis cuando
/// está disponible (informe, «R2»; patrón <i>cache-aside</i>, ADR-005).
/// </summary>
/// <remarks>
/// El informe define R2 como «las N valoraciones con mayor FechaValoración», pero el proyecto no fijó un valor de
/// N (deuda del #73/#86, no de esta caché): este caso de uso cachea y devuelve el historial completo, ya ordenado
/// de la más a la menos reciente, a propósito. Si se define N más adelante, se recorta aquí sin tocar la clave ni
/// el resto del patrón <i>cache-aside</i>.
/// <para>
/// Cada valoración dice si tiene una revalorización pendiente (#497), para que el panel del paciente no vuelva a
/// ofrecer pedirla. Va dentro de lo cacheado: la caché la invalidan tanto la solicitud como el registro del
/// resultado de una revalorización.
/// </para>
/// </remarks>
internal sealed class ListarValoracionesPorPacienteHandler(
    IPacienteRepository pacientes,
    IMenuRepository menus,
    IValoracionRepository valoraciones,
    IRevalorizacionRepository revalorizaciones,
    NombresDeValoraciones nombres,
    ICache cache,
    INutricionistaRepository nutricionistas,
    IIdentidadAutenticada identidad) : IHandler<ListarValoracionesPorPacienteQuery, IReadOnlyList<ValoracionDto>>
{
    /// <exception cref="NoEncontradoException">Si el paciente no existe.</exception>
    public async Task<IReadOnlyList<ValoracionDto>> HandleAsync(ListarValoracionesPorPacienteQuery solicitud, CancellationToken ct)
    {
        // La caché guarda la lista completa del paciente, igual para todos; el filtro por dieta (RF-07) se aplica
        // después, así el nutricionista, que es quien más la consulta, también la aprovecha (RNF-01).
        var todas = await ListaCompletaAsync(solicitud.PacienteId, ct);

        var autorizadas = await AutorizacionPorDieta.DietasAutorizadasAsync(identidad, nutricionistas, ct);
        if (autorizadas is null)
        {
            return todas;
        }

        var dietaDeMenu = (await menus.GetByPacienteAsync(solicitud.PacienteId, ct))
            .ToDictionary(m => m.Id, m => m.DietaId);
        return [.. todas.Where(v => EsDeDietaAutorizada(v.MenuId, dietaDeMenu, autorizadas))];
    }

    private async Task<IReadOnlyList<ValoracionDto>> ListaCompletaAsync(Guid pacienteId, CancellationToken ct)
    {
        var clave = CacheDeValoracionesRecientes.Clave(pacienteId);
        var cacheado = await cache.ObtenerAsync<List<ValoracionDto>>(clave, ct);
        if (cacheado is not null)
        {
            return cacheado;
        }

        _ = await pacientes.GetByIdAsync(pacienteId, ct)
            ?? throw new NoEncontradoException("paciente", pacienteId);

        var resultado = await valoraciones.GetByPacienteAsync(pacienteId, ct);
        var conNombres = await nombres.ConNombresAsync(resultado, ct);

        var conPendiente = (await revalorizaciones.GetByPacienteAsync(pacienteId, ct))
            .Where(r => r.ValoracionGeneradaId is null)
            .Select(r => r.ValoracionRevisadaId)
            .ToHashSet();
        List<ValoracionDto> dtos = [.. conNombres.Select(v => v with { RevalorizacionPendiente = conPendiente.Contains(v.Id) })];

        await cache.GuardarAsync(clave, dtos, CacheDeValoracionesRecientes.TiempoDeVida, ct);
        return dtos;
    }

    /// <summary>
    /// Indica si la valoración pertenece a una dieta que el nutricionista atiende.
    /// </summary>
    private static bool EsDeDietaAutorizada(
        Guid menuId,
        IReadOnlyDictionary<Guid, Guid> dietaDeMenu,
        IReadOnlySet<Guid> autorizadas)
        => dietaDeMenu.TryGetValue(menuId, out var dietaId) && autorizadas.Contains(dietaId);
}
