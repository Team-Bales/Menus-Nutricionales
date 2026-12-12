using Menus.Client.Administracion;
using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints administrativos de nutricionistas, pacientes y salas.</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface IAdministracionApi
{
    /// <summary>Una página de nutricionistas, opcionalmente de una especialidad (<c>GET api/nutricionistas</c>).</summary>
    Task<Pagina<Nutricionista>> ListarNutricionistasAsync(Guid? especialidadId, int page, int size, CancellationToken ct = default);

    /// <summary>Una página de pacientes, con filtros opcionales por sala y por dieta (<c>GET api/pacientes</c>).</summary>
    Task<Pagina<Paciente>> ListarPacientesAsync(Guid? salaId, Guid? dietaId, int page, int size, CancellationToken ct = default);

    /// <summary>Un paciente con su sala y sus dietas inscritas (<c>GET api/pacientes/{id}</c>).</summary>
    Task<PacienteDetalle> ObtenerPacienteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Inscribe al paciente en una dieta (<c>POST api/pacientes/{id}/dietas</c>).</summary>
    Task InscribirPacienteEnDietaAsync(Guid pacienteId, Guid dietaId, CancellationToken ct = default);

    /// <summary>Retira la inscripción del paciente en una dieta (<c>DELETE api/pacientes/{id}/dietas/{dietaId}</c>).</summary>
    Task DesinscribirPacienteDeDietaAsync(Guid pacienteId, Guid dietaId, CancellationToken ct = default);

    /// <summary>Registra el consentimiento del paciente para el soporte de IA (<c>POST api/pacientes/{id}/consentimiento-ia</c>).</summary>
    Task RegistrarConsentimientoIAAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>Revoca el consentimiento del paciente para el soporte de IA (<c>DELETE api/pacientes/{id}/consentimiento-ia</c>).</summary>
    Task RevocarConsentimientoIAAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>Un nutricionista con sus dietas autorizadas (<c>GET api/nutricionistas/{id}</c>).</summary>
    Task<NutricionistaDetalle> ObtenerNutricionistaAsync(Guid id, CancellationToken ct = default);

    /// <summary>Cambia el nombre y la especialidad del nutricionista (<c>PUT api/nutricionistas/{id}</c>, solo Admin).</summary>
    /// <exception cref="ApiException">404 si no existe; 422 con los errores por campo.</exception>
    Task ActualizarNutricionistaAsync(Guid nutricionistaId, NutricionistaEdicionFormulario formulario, CancellationToken ct = default);

    /// <summary>Cambia el nombre, la edad y la sala del paciente (<c>PUT api/pacientes/{id}</c>, solo Admin).</summary>
    /// <exception cref="ApiException">404 si no existe; 422 con los errores por campo.</exception>
    Task ActualizarPacienteAsync(Guid pacienteId, PacienteEdicionFormulario formulario, CancellationToken ct = default);

    /// <summary>Autoriza al nutricionista en una dieta (<c>POST api/nutricionistas/{id}/dietas</c>).</summary>
    Task AutorizarDietaAsync(Guid nutricionistaId, Guid dietaId, CancellationToken ct = default);

    /// <summary>Revoca la autorización del nutricionista en una dieta (<c>DELETE api/nutricionistas/{id}/dietas/{dietaId}</c>).</summary>
    Task RevocarDietaAsync(Guid nutricionistaId, Guid dietaId, CancellationToken ct = default);

    /// <summary>Designa al nutricionista jefe de nutrición (<c>POST api/nutricionistas/{id}/rol-jefe</c>).</summary>
    Task AsignarRolJefeAsync(Guid nutricionistaId, CancellationToken ct = default);

    /// <summary>Retira al nutricionista la jefatura (<c>DELETE api/nutricionistas/{id}/rol-jefe</c>).</summary>
    Task RetirarRolJefeAsync(Guid nutricionistaId, CancellationToken ct = default);

    /// <summary>Todas las salas (<c>GET api/salas</c>).</summary>
    Task<IReadOnlyList<Sala>> ListarSalasAsync(CancellationToken ct = default);

    /// <summary>Cantidad de pacientes de una sala: el total de <c>GET api/pacientes?sala=…</c>, pidiendo una página de un solo elemento.</summary>
    Task<int> ContarPacientesEnSalaAsync(Guid salaId, CancellationToken ct = default);

    /// <summary>Crea una sala y devuelve su id (<c>POST api/salas</c>).</summary>
    Task<Guid> CrearSalaAsync(SalaFormulario formulario, CancellationToken ct = default);

    /// <summary>Renombra una sala (<c>PUT api/salas/{id}</c>).</summary>
    Task ActualizarSalaAsync(Guid salaId, SalaFormulario formulario, CancellationToken ct = default);

    /// <summary>Elimina una sala (<c>DELETE api/salas/{id}</c>).</summary>
    Task EliminarSalaAsync(Guid salaId, CancellationToken ct = default);

    /// <summary>Da de alta la cuenta de un nutricionista (<c>POST api/auth/registro/nutricionista</c>, solo Admin).</summary>
    /// <returns>El identificador del nutricionista creado.</returns>
    /// <exception cref="ApiException">409 si el correo ya existe; 422 con los errores por campo.</exception>
    Task<Guid> RegistrarNutricionistaAsync(NutricionistaNuevoFormulario formulario, CancellationToken ct = default);

    /// <summary>Da de alta la cuenta de un paciente (<c>POST api/auth/registro/paciente</c>, solo Admin).</summary>
    /// <returns>El identificador del paciente creado.</returns>
    /// <exception cref="ApiException">409 si el correo ya existe; 422 con los errores por campo.</exception>
    Task<Guid> RegistrarPacienteAsync(PacienteNuevoFormulario formulario, CancellationToken ct = default);
}
