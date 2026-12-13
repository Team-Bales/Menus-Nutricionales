using Menus.Application.Comun;
using Menus.Domain;

namespace Menus.Application.Inicio;

/// <summary>
/// Devuelve las métricas del inicio que corresponden al rol de la sesión (#511): el Admin recibe los totales del
/// sistema, el nutricionista las de las dietas que atiende (RF-07) y el paciente las suyas. Cada una la calcula su
/// propia clase, para que una sola petición sirva a los tres roles sin que uno vea datos de otro.
/// </summary>
internal sealed class ObtenerResumenDeInicioHandler(
    MetricasDeAdmin admin,
    MetricasDeNutricionista nutricionista,
    MetricasDePaciente paciente,
    IIdentidadAutenticada identidad) : IHandler<ObtenerResumenDeInicioQuery, ResumenDeInicioDto>
{
    /// <exception cref="AccesoDenegadoException">Si el rol de la sesión no es Admin, Nutricionista ni Paciente.</exception>
    public async Task<ResumenDeInicioDto> HandleAsync(ObtenerResumenDeInicioQuery solicitud, CancellationToken ct)
    {
        var metricas = identidad.Rol switch
        {
            RolesUsuario.Admin => await admin.CalcularAsync(ct),
            RolesUsuario.Nutricionista => await nutricionista.CalcularAsync(identidad.EntidadId, ct),
            RolesUsuario.Paciente => await paciente.CalcularAsync(identidad.EntidadId, ct),
            _ => throw new AccesoDenegadoException("Tu rol no tiene resumen de inicio."),
        };

        return new ResumenDeInicioDto(metricas);
    }
}
