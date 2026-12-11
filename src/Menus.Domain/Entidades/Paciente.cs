using Menus.Domain.Abstractions;
using Menus.Domain.Excepciones;

namespace Menus.Domain.Entidades;

/// <summary>
/// Destinatario de los menús nutricionales. Pertenece a una sala de hospitalización
/// y puede estar inscrito en una o más dietas activas.
/// </summary>
public sealed class Paciente : Entity<Guid>
{
    private readonly List<PacienteDieta> _dietas = [];

    /// <param name="id">Identificador único del paciente.</param>
    /// <param name="nombre">Nombre del paciente (no vacío).</param>
    /// <param name="edad">Edad en años enteros, mayor o igual que cero (RD-06).</param>
    /// <param name="salaId">Sala de hospitalización a la que pertenece.</param>
    /// <exception cref="DatoInvalidoException">
    /// Si <paramref name="nombre"/> es nulo o solo espacios, o si <paramref name="edad"/> es negativa.
    /// </exception>
    public Paciente(Guid id, string nombre, int edad, Guid salaId) : base(id)
    {
        ExigirDatos(nombre, edad);

        Nombre = nombre;
        Edad = edad;
        SalaId = salaId;
    }

    /// <summary>Nombre del paciente (no vacío).</summary>
    public string Nombre { get; private set; }

    /// <summary>Edad en años enteros (&gt;= 0).</summary>
    public int Edad { get; private set; }

    /// <summary>FK → Sala de hospitalización a la que pertenece.</summary>
    public Guid SalaId { get; private set; }

    /// <summary>
    /// Indica si el paciente autorizó el uso de sus datos clínicos en el soporte de IA (#334). Por defecto
    /// <see langword="false"/>: sin consentimiento, las combinaciones poco frecuentes se generalizan u omiten antes
    /// de llegar al modelo (contrato de IA, §5.2).
    /// </summary>
    public bool ConsentimientoIA { get; private set; }

    /// <summary>
    /// Fecha y hora (UTC) del último registro o revocación del consentimiento, o <see langword="null"/> si nunca se
    /// registró.
    /// </summary>
    public DateTime? FechaConsentimientoIA { get; private set; }

    /// <summary>
    /// Usuario que registró o revocó el consentimiento, o <see langword="null"/> si nunca se registró.
    /// </summary>
    public Guid? RegistradoPorUsuarioId { get; private set; }

    /// <summary>
    /// Dietas en las que el paciente está inscrito (solo lectura).
    /// </summary>
    public IReadOnlyCollection<PacienteDieta> Dietas => _dietas.AsReadOnly();

    /// <summary>
    /// Registra el consentimiento del paciente para el uso de sus datos en el soporte de IA (#334). Es idempotente:
    /// volver a registrarlo actualiza la fecha y el usuario.
    /// </summary>
    /// <param name="fecha">Fecha y hora del registro.</param>
    /// <param name="registradoPorUsuarioId">Usuario que lo registra.</param>
    /// <exception cref="DatoInvalidoException">
    /// Si <paramref name="fecha"/> es la fecha por defecto o <paramref name="registradoPorUsuarioId"/> está vacío.
    /// </exception>
    public void RegistrarConsentimientoIA(DateTime fecha, Guid registradoPorUsuarioId)
    {
        ExigirRegistroDeConsentimiento(fecha, registradoPorUsuarioId);

        ConsentimientoIA = true;
        FechaConsentimientoIA = fecha;
        RegistradoPorUsuarioId = registradoPorUsuarioId;
    }

    /// <summary>
    /// Revoca el consentimiento del paciente (#334). Deja de aplicarse desde la siguiente petición; la fecha y el
    /// usuario quedan registrados para poder auditar la revocación.
    /// </summary>
    /// <param name="fecha">Fecha y hora de la revocación.</param>
    /// <param name="registradoPorUsuarioId">Usuario que la registra.</param>
    /// <exception cref="DatoInvalidoException">
    /// Si <paramref name="fecha"/> es la fecha por defecto o <paramref name="registradoPorUsuarioId"/> está vacío.
    /// </exception>
    public void RevocarConsentimientoIA(DateTime fecha, Guid registradoPorUsuarioId)
    {
        ExigirRegistroDeConsentimiento(fecha, registradoPorUsuarioId);

        ConsentimientoIA = false;
        FechaConsentimientoIA = fecha;
        RegistradoPorUsuarioId = registradoPorUsuarioId;
    }

    /// <summary>
    /// Inscribe al paciente en una dieta. Lanza excepción si ya está inscrito en ella.
    /// </summary>
    /// <param name="dietaId">Identificador de la dieta.</param>
    /// <returns>La inscripción creada.</returns>
    /// <exception cref="ReglaDeNegocioException">Si el paciente ya está inscrito en esa dieta.</exception>
    public PacienteDieta InscribirDieta(Guid dietaId)
    {
        if (_dietas.Any(d => d.DietaId == dietaId))
        {
            throw new ReglaDeNegocioException($"El paciente ya está inscrito en la dieta {dietaId}.");
        }

        var inscripcion = new PacienteDieta(Id, dietaId);
        _dietas.Add(inscripcion);
        return inscripcion;
    }

    /// <summary>Retira la inscripción del paciente en la dieta indicada.</summary>
    /// <remarks>
    /// Las asignaciones ya hechas y los servicios ya registrados no cambian: se conserva el historial.
    /// Que el paciente esté inscrito en la dieta del menú se comprueba al asignarlo (RS-04) y, tras esta baja,
    /// también al registrar un servicio (lo hace el caso de uso antes de llamar a
    /// <see cref="Menu.RegistrarServicio"/>, que no conoce las dietas del paciente), por lo que ya no se registran
    /// servicios nuevos de los menús de esta dieta, ni siquiera días anteriores con retraso; no se guarda fecha
    /// de baja (no hay columna ni migración) y esa consecuencia es aceptada a propósito.
    /// </remarks>
    /// <param name="dietaId">Identificador de la dieta.</param>
    /// <exception cref="ReglaDeNegocioException">Si el paciente no está inscrito en esa dieta.</exception>
    public void DesinscribirDieta(Guid dietaId)
    {
        var inscripcion = _dietas.SingleOrDefault(d => d.DietaId == dietaId)
            ?? throw new ReglaDeNegocioException($"El paciente no está inscrito en la dieta {dietaId}.");

        _dietas.Remove(inscripcion);
    }

    /// <summary>
    /// Traslada al paciente a otra sala de hospitalización. Actualiza la fila del paciente, sin dejar
    /// historial del traslado (§4.5 del informe): la sala anterior no se registra en ningún lado.
    /// </summary>
    /// <param name="salaId">Identificador de la nueva sala de hospitalización.</param>
    public void TrasladarASala(Guid salaId)
    {
        SalaId = salaId;
    }

    /// <summary>
    /// Cambia el nombre y la edad del paciente (issue #73), con las mismas reglas que al registrarlo. Como el
    /// traslado, actualiza la fila sin dejar historial.
    /// </summary>
    /// <param name="nombre">Nuevo nombre (no vacío).</param>
    /// <param name="edad">Nueva edad en años enteros, mayor o igual que cero (RD-06).</param>
    /// <exception cref="DatoInvalidoException">
    /// Si <paramref name="nombre"/> es nulo o solo espacios, o si <paramref name="edad"/> es negativa. En ese caso el
    /// paciente no cambia.
    /// </exception>
    public void ActualizarDatos(string nombre, int edad)
    {
        ExigirDatos(nombre, edad);

        Nombre = nombre;
        Edad = edad;
    }

    private static void ExigirDatos(string nombre, int edad)
    {
        DatoInvalidoException.SiVacio(nombre);
        if (edad < 0)
        {
            throw new DatoInvalidoException(nameof(edad), "La edad no puede ser negativa.");
        }
    }

    private static void ExigirRegistroDeConsentimiento(DateTime fecha, Guid registradoPorUsuarioId)
    {
        if (fecha == default)
        {
            throw new DatoInvalidoException(nameof(fecha), "La fecha del consentimiento es obligatoria.");
        }

        if (registradoPorUsuarioId == Guid.Empty)
        {
            throw new DatoInvalidoException(nameof(registradoPorUsuarioId), "El consentimiento debe indicar quién lo registra.");
        }
    }
}
