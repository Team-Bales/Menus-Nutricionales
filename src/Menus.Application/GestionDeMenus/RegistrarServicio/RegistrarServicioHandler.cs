using Menus.Application.Comun;
using Menus.Domain;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Excepciones;

namespace Menus.Application.GestionDeMenus.RegistrarServicio;

/// <summary>Registra el servicio y sus consumos en el agregado del menú, y confirma una sola vez.</summary>
/// <remarks>
/// <para>
/// Las reglas son del agregado (<c>Menu.RegistrarServicio</c> y <c>Menu.RegistrarConsumo</c>): que el menú sea
/// final, que esté asignado al paciente, que no se le haya servido ya ese día (RC-17), que el día no sea futuro ni
/// anterior a la aprobación (RS-14, respaldada en la base), que cada ítem esté en el menú (RX-01, clave foránea hacia
/// la inclusión) y que no se repita en el servicio (RC-14). Si una falla, no se guarda nada.
/// </para>
/// <para>
/// Lo registra cualquier nutricionista: es un registro clínico, y la autorización para la dieta delimita crear y
/// validar menús (RF-06, RF-07), no servirlos. También lo registra el propio paciente, que es quien sabe qué aceptó
/// (#385; glosario, «Consumo»), pero solo de lo suyo. Esa comprobación va aquí y no en una política de la API, porque
/// en la ruta el paciente no es el parámetro <c>id</c> (que es el menú). El administrador no registra datos clínicos.
/// </para>
/// </remarks>
internal sealed class RegistrarServicioHandler(
    IMenuRepository menus,
    IPacienteRepository pacientes,
    IUnitOfWork unidadDeTrabajo,
    IIdentidadAutenticada identidad) : IHandler<RegistrarServicioCommand, Unidad>
{
    /// <exception cref="AccesoDenegadoException">
    /// Si quien registra no es un nutricionista ni el paciente del servicio.
    /// </exception>
    /// <exception cref="NoEncontradoException">Si el menú o el paciente no existen.</exception>
    /// <exception cref="ReglaDeNegocioException">
    /// Si el menú no es final, si no está asignado al paciente, si ya se le sirvió ese día, si un ítem no está en el
    /// menú o si se repite; o si el paciente ya no está inscrito en la dieta del menú (RS-04, tras una baja ya no se
    /// registran servicios de sus menús).
    /// </exception>
    /// <exception cref="DatoInvalidoException">Si el día es futuro o anterior a la aprobación del menú.</exception>
    public async Task<Unidad> HandleAsync(RegistrarServicioCommand solicitud, CancellationToken ct)
    {
        // Va antes de buscar el menú: el paciente está en la ruta, así que no hace falta leer nada para decidirlo, y
        // otro paciente no puede averiguar si un menú existe.
        if (identidad.Rol != RolesUsuario.Nutricionista && !identidad.EsElPaciente(solicitud.PacienteId))
        {
            throw new AccesoDenegadoException("Un paciente solo registra el consumo de sus propios servicios.");
        }

        var menu = await menus.GetByIdAsync(solicitud.MenuId, ct)
            ?? throw new NoEncontradoException("menú", solicitud.MenuId);

        // Sin esto, un paciente que no existe daría el mismo 409 que uno al que no se le asignó el menú.
        var paciente = await pacientes.GetByIdAsync(solicitud.PacienteId, ct)
            ?? throw new NoEncontradoException("paciente", solicitud.PacienteId);

        // RS-04: un paciente solo recibe menús de las dietas en las que está inscrito. Tras darse de baja de una
        // dieta, ya no se registran servicios de los menús de esa dieta, ni siquiera días anteriores con retraso;
        // las asignaciones y los servicios ya registrados se conservan. Se comprueba en la aplicación (no en un
        // trigger de BD: trg_r6_23 solo corre al asignar), y se aplica tanto al nutricionista como al propio paciente.
        if (paciente.Dietas.All(d => d.DietaId != menu.DietaId))
        {
            throw new ReglaDeNegocioException(
                $"El paciente {paciente.Id} no está inscrito en la dieta del menú (RS-04): " +
                "tras darse de baja de una dieta ya no se pueden registrar servicios de sus menús, " +
                "aunque tenga menús asignados o servicios pendientes por registrar.",
                "RS-04");
        }

        menu.RegistrarServicio(solicitud.PacienteId, solicitud.Fecha);
        foreach (var consumo in solicitud.Consumos)
        {
            menu.RegistrarConsumo(solicitud.PacienteId, solicitud.Fecha, consumo.ItemId, consumo.Aceptacion);
        }

        await unidadDeTrabajo.CommitAsync(ct);
        return Unidad.Valor;
    }
}
