using Menus.Domain.Abstractions;
using Menus.Domain.Excepciones;

namespace Menus.Domain.Entidades;

/// <summary>
/// Solicitud de reevaluación de una valoración nutricional por el paciente valorado.
/// Puede generar, posteriormente, una nueva valoración nutricional.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué no guarda el paciente solicitante.</b> El solicitante es siempre el paciente de la valoración que se
/// revisa (RS-09), así que se deduce de ella: valoración revisada → asignación → paciente. Si se guardara, valdría
/// la dependencia valoración revisada → paciente, y como la valoración revisada no es clave (una valoración puede
/// revisarse varias veces), sería una dependencia transitiva: la tabla no estaría en 3FN. El #12 (§2.3) la había
/// dejado así como redundancia controlada; el profesor exige al menos la 3FN (feedback del 19/10), así que se adoptó
/// la otra opción del #12: quitar el paciente, con lo que la tabla queda en BCNF y RS-09 se cumple por estructura.
/// </para>
/// <para>
/// Que quien solicita sea de verdad el paciente valorado (y no otro usuario) es una comprobación de autorización
/// que hace la capa de aplicación al recibir la solicitud.
/// </para>
/// </remarks>
public sealed class Revalorizacion : Entity<Guid>
{
    /// <summary>
    /// Código de la regla «a lo sumo una revalorización pendiente por valoración» (#497). Una valoración puede
    /// revisarse varias veces, pero de una en una: hasta que la pendiente genere su valoración, no se pide otra.
    /// </summary>
    public const string ReglaPendienteUnica = "RS-20";

    /// <summary>Mensaje de la regla <see cref="ReglaPendienteUnica"/>.</summary>
    public const string MensajePendienteDuplicada = "Ya hay una revalorización pendiente de esta valoración.";

    /// <param name="id">Identificador único de la revalorización.</param>
    /// <param name="fechaSolicitud">Fecha y hora en que se solicita la revalorización.</param>
    /// <param name="nutricionistaId">Identificador del nutricionista que la ejecuta.</param>
    /// <param name="valoracionRevisadaId">
    /// Identificador de la valoración que se revisa; su paciente es el solicitante (RS-09).
    /// </param>
    public Revalorizacion(
        Guid id,
        DateTime fechaSolicitud,
        Guid nutricionistaId,
        Guid valoracionRevisadaId)
        : base(id)
    {
        if (fechaSolicitud.Kind != DateTimeKind.Utc)
        {
            throw new DatoInvalidoException(nameof(fechaSolicitud), "El instante de solicitud debe estar en UTC (DateTimeKind.Utc).");
        }

        FechaSolicitud = fechaSolicitud;
        NutricionistaId = nutricionistaId;
        ValoracionRevisadaId = valoracionRevisadaId;
    }

    /// <summary>Fecha y hora en que el paciente solicitó la revalorización.</summary>
    public DateTime FechaSolicitud { get; }

    /// <summary>FK → Nutricionista que ejecuta la revalorización.</summary>
    public Guid NutricionistaId { get; }

    /// <summary>FK → Valoración nutricional que se revisa. Su paciente es el que solicita la revalorización.</summary>
    public Guid ValoracionRevisadaId { get; }

    /// <summary>
    /// FK → Valoración nutricional generada al completar la revalorización; es
    /// <see langword="null"/> mientras la solicitud está pendiente.
    /// </summary>
    public Guid? ValoracionGeneradaId { get; private set; }

    /// <summary>Registra la valoración nutricional generada al completar la revalorización.</summary>
    /// <param name="valoracionGeneradaId">Identificador de la valoración generada.</param>
    /// <exception cref="ReglaDeNegocioException">Si la revalorización ya generó una valoración o si la valoración generada es la misma que la revisada.</exception>
    public void RegistrarValoracionGenerada(Guid valoracionGeneradaId)
    {
        if (ValoracionGeneradaId is not null)
        {
            throw new ReglaDeNegocioException("La revalorización ya tiene una valoración generada.");
        }

        if (valoracionGeneradaId == ValoracionRevisadaId)
        {
            throw new ReglaDeNegocioException(
                "La revalorización no puede generar la misma valoración que revisa.");
        }

        ValoracionGeneradaId = valoracionGeneradaId;
    }
}
