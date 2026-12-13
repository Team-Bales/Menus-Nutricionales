using Menus.Application.Comun;
using Menus.Domain;

namespace Menus.Application.Inicio;

/// <summary>
/// Devuelve la cola de pendientes que corresponde al rol de la sesión (#512): el nutricionista, lo que le piden y lo
/// que pasa en sus dietas (RF-07); el paciente, las valoraciones nuevas suyas; el Admin, lo que le falta al catálogo
/// (pacientes sin dieta, nutricionistas sin dietas y dietas sin menús). Los pendientes se calculan de lo que ya
/// existe, sin guardar notificaciones: «visto» lo recuerda solo el cliente.
/// </summary>
internal sealed class ObtenerPendientesDeInicioHandler(
    PendientesDeNutricionista nutricionista,
    PendientesDePaciente paciente,
    PendientesDeAdmin admin,
    IIdentidadAutenticada identidad) : IHandler<ObtenerPendientesDeInicioQuery, PendientesDeInicioDto>
{
    /// <summary>Cuántos pendientes como máximo se devuelven; el total sigue contando todos.</summary>
    public const int MaximoDeElementos = 50;

    /// <summary>Días que una valoración se considera nueva.</summary>
    public const int DiasDeNovedad = 7;

    /// <exception cref="AccesoDenegadoException">Si el rol de la sesión no es Admin, Nutricionista ni Paciente.</exception>
    public async Task<PendientesDeInicioDto> HandleAsync(ObtenerPendientesDeInicioQuery solicitud, CancellationToken ct)
    {
        var pendientes = identidad.Rol switch
        {
            RolesUsuario.Admin => await admin.CalcularAsync(ct),
            RolesUsuario.Nutricionista => await nutricionista.CalcularAsync(identidad.EntidadId, ct),
            RolesUsuario.Paciente => await paciente.CalcularAsync(identidad.EntidadId, ct),
            _ => throw new AccesoDenegadoException("Tu rol no tiene cola de pendientes."),
        };

        var ordenados = pendientes.OrderByDescending(p => p.Fecha).ToList();
        return new PendientesDeInicioDto(ordenados.Count, [.. ordenados.Take(MaximoDeElementos)]);
    }
}
