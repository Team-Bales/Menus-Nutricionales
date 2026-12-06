using Menus.Application.Comun;
using Menus.Application.GestionDeMenus;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;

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
/// </remarks>
internal sealed class ListarValoracionesPorPacienteHandler(
    IPacienteRepository pacientes,
    IMenuRepository menus,
    IValoracionRepository valoraciones,
    NombresDeValoraciones nombres,
    ICache cache,
    INutricionistaRepository nutricionistas,
    IIdentidadAutenticada identidad) : IHandler<ListarValoracionesPorPacienteQuery, IReadOnlyList<ValoracionDto>>
{
    /// <exception cref="NoEncontradoException">Si el paciente no existe.</exception>
    public async Task<IReadOnlyList<ValoracionDto>> HandleAsync(ListarValoracionesPorPacienteQuery solicitud, CancellationToken ct)
    {
        var clave = CacheDeValoracionesRecientes.Clave(solicitud.PacienteId);

        // Un nutricionista recibe solo las valoraciones de las dietas que atiende (RF-07): ese filtrado depende de
        // quién consulta, así que la caché compartida por paciente no se usa ni se escribe para él.
        var autorizadas = await AutorizacionPorDieta.DietasAutorizadasAsync(identidad, nutricionistas, ct);
        if (autorizadas is null)
        {
            return await SinFiltroDeDieta(clave, ct);

            async Task<IReadOnlyList<ValoracionDto>> SinFiltroDeDieta(string claveCache, CancellationToken token)
            {
                var cacheado = await cache.ObtenerAsync<List<ValoracionDto>>(claveCache, token);
                if (cacheado is not null)
                {
                    return cacheado;
                }

                _ = await pacientes.GetByIdAsync(solicitud.PacienteId, token)
                    ?? throw new NoEncontradoException("paciente", solicitud.PacienteId);

                var resultado = await valoraciones.GetByPacienteAsync(solicitud.PacienteId, token);
                var dtos = await nombres.ConNombresAsync(resultado, token);

                await cache.GuardarAsync(claveCache, dtos, CacheDeValoracionesRecientes.TiempoDeVida, token);
                return dtos;
            }
        }

        _ = await pacientes.GetByIdAsync(solicitud.PacienteId, ct)
            ?? throw new NoEncontradoException("paciente", solicitud.PacienteId);

        var dietaDeMenu = (await menus.GetByPacienteAsync(solicitud.PacienteId, ct))
            .ToDictionary(m => m.Id, m => m.DietaId);
        var resultado = await valoraciones.GetByPacienteAsync(solicitud.PacienteId, ct);
        resultado = [.. resultado.Where(v => EsDeDietaAutorizada(v, dietaDeMenu, autorizadas))];

        return await nombres.ConNombresAsync(resultado, ct);
    }

    /// <summary>
    /// Indica si la valoración pertenece a una dieta que el nutricionista atiende.
    /// </summary>
    private static bool EsDeDietaAutorizada(
        ValoracionNutricional valoracion,
        IReadOnlyDictionary<Guid, Guid> dietaDeMenu,
        IReadOnlySet<Guid> autorizadas)
    {
        if (!dietaDeMenu.TryGetValue(valoracion.MenuId, out var dietaId))
        {
            return false;
        }

        return autorizadas.Contains(dietaId);
    }
}
