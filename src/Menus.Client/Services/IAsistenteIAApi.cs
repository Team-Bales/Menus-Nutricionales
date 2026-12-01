using Menus.Client.AsistenteIA;

namespace Menus.Client.Services;

/// <summary>Puerto del cliente para la asistencia de IA (#332): las consultas del nutricionista y la explicación.</summary>
public interface IAsistenteIAApi
{
    /// <summary>Solicita una explicación, recomendación o guion para el caso seleccionado (<c>POST api/ia/consultas</c>).</summary>
    /// <param name="solicitud">Tarea, valoración, bloques y pregunta opcional elegidos por el nutricionista.</param>
    /// <param name="ct">Token para cancelar la consulta HTTP.</param>
    /// <returns>La respuesta verificada por la API, con su trazabilidad.</returns>
    Task<RespuestaDeIA> ConsultarAsync(SolicitudDeIA solicitud, CancellationToken ct = default);

    /// <summary>Las valoraciones de un paciente, para elegir el caso (<c>GET api/pacientes/{id}/valoraciones</c>).</summary>
    /// <param name="pacienteId">El paciente.</param>
    /// <param name="ct">Token para cancelar la consulta HTTP.</param>
    /// <returns>Sus valoraciones, de la más reciente a la más antigua.</returns>
    Task<IReadOnlyList<ValoracionDelPaciente>> ListarValoracionesAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>
    /// La explicación determinista de una valoración (<c>GET api/valoraciones/{id}/explicacion</c>, §11.2): nunca llama
    /// al modelo, y la ve el paciente valorado y el personal.
    /// </summary>
    /// <param name="valoracionId">La valoración.</param>
    /// <param name="ct">Token para cancelar la consulta HTTP.</param>
    /// <returns>La explicación, con <see cref="RespuestaDeIA.GeneradoPorIA"/> en <see langword="false"/>.</returns>
    Task<RespuestaDeIA> ExplicarAsync(Guid valoracionId, CancellationToken ct = default);
}
