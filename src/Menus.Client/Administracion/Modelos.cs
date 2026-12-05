using System.ComponentModel.DataAnnotations;

namespace Menus.Client.Administracion;

/// <summary>Nutricionista mostrado en la administración.</summary>
public sealed record Nutricionista(Guid Id, string Nombre, Guid EspecialidadId, bool EsJefe);

/// <summary>Detalle de un nutricionista y sus dietas autorizadas.</summary>
public sealed record NutricionistaDetalle(Guid Id, string Nombre, Guid EspecialidadId, bool EsJefe, IReadOnlyList<DietaAutorizada> DietasAutorizadas);

/// <summary>Relación de autorización entre un nutricionista y una dieta.</summary>
public sealed record DietaAutorizada(Guid DietaId);

/// <summary>Sala de hospitalización.</summary>
public sealed record Sala(Guid Id, string Nombre);

/// <summary>Paciente mostrado en la gestión: los datos del listado.</summary>
public sealed record Paciente(Guid Id, string Nombre, int Edad, Guid SalaId);

/// <summary>Detalle de un paciente, con su sala, sus dietas inscritas y su consentimiento para la IA.</summary>
public sealed record PacienteDetalle(
    Guid Id,
    string Nombre,
    int Edad,
    SalaDelPaciente Sala,
    IReadOnlyList<DietaInscrita> Dietas,
    ConsentimientoIAPaciente? ConsentimientoIA = null);

/// <summary>Consentimiento del paciente para el uso de sus datos clínicos en el soporte de IA (#334).</summary>
/// <param name="Otorgado"><see langword="true"/> si autoriza; <see langword="false"/> si lo revocó.</param>
/// <param name="Fecha">Fecha del último registro o revocación; <see langword="null"/> si nunca se registró.</param>
/// <param name="RegistradoPorUsuarioId">Usuario que lo registró o revocó.</param>
/// <param name="RegistradoPorEmail">Correo de ese usuario, si la API lo pudo resolver.</param>
public sealed record ConsentimientoIAPaciente(
    bool Otorgado,
    DateTime? Fecha,
    Guid? RegistradoPorUsuarioId,
    string? RegistradoPorEmail);

/// <summary>Sala de un paciente, con su nombre.</summary>
public sealed record SalaDelPaciente(Guid Id, string Nombre);

/// <summary>Dieta en la que está inscrito un paciente, con su nombre.</summary>
public sealed record DietaInscrita(Guid Id, string Nombre);

/// <summary>Datos editables de una sala.</summary>
public sealed class SalaFormulario
{
    /// <summary>Nombre de la sala; obligatorio, hasta 100 caracteres.</summary>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;
}

/// <summary>
/// Datos editables de un nutricionista (#396). Las reglas son las de la API (<c>ActualizarNutricionistaValidator</c>)
/// para avisar antes de enviar; la API vuelve a validarlas y sus errores 422 se muestran junto a cada campo.
/// </summary>
public class NutricionistaEdicionFormulario
{
    /// <summary>Nombre del nutricionista; obligatorio, hasta 150 caracteres.</summary>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar 150 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Especialidad elegida; <see cref="Guid.Empty"/> mientras no se elige.</summary>
    [IdElegido(ErrorMessage = "Elige una especialidad.")]
    public Guid EspecialidadId { get; set; }
}

/// <summary>
/// Alta de un nutricionista por el Admin (#389). Reutiliza los datos editables (#396) y agrega la cuenta.
/// </summary>
public sealed class NutricionistaNuevoFormulario : NutricionistaEdicionFormulario
{
    /// <summary>Correo con el que inicia sesión; obligatorio, con formato de correo y hasta 254 caracteres.</summary>
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(254, ErrorMessage = "El correo no puede superar 254 caracteres.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Contraseña inicial; entre 8 y 100 caracteres.</summary>
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener entre 8 y 100 caracteres.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Datos editables de un paciente (#396). Las reglas son las de la API (<c>ActualizarPacienteValidator</c>) para
/// avisar antes de enviar; la API vuelve a validarlas y sus errores 422 se muestran junto a cada campo.
/// </summary>
public class PacienteEdicionFormulario
{
    /// <summary>Nombre del paciente; obligatorio, hasta 150 caracteres.</summary>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar 150 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Edad en años; entre 1 y 150.</summary>
    [Range(1, 150, ErrorMessage = "La edad debe estar entre 1 y 150 años.")]
    public int Edad { get; set; }

    /// <summary>Sala de hospitalización elegida; <see cref="Guid.Empty"/> mientras no se elige.</summary>
    [IdElegido(ErrorMessage = "Elige una sala.")]
    public Guid SalaId { get; set; }
}

/// <summary>
/// Alta de un paciente por el Admin (#389). Reutiliza los datos editables (#396) y agrega la cuenta.
/// </summary>
public sealed class PacienteNuevoFormulario : PacienteEdicionFormulario
{
    /// <summary>Correo con el que inicia sesión; obligatorio, con formato de correo y hasta 254 caracteres.</summary>
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(254, ErrorMessage = "El correo no puede superar 254 caracteres.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Contraseña inicial; entre 8 y 100 caracteres.</summary>
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener entre 8 y 100 caracteres.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Exige que un selector tenga un valor elegido, es decir, un identificador distinto de <see cref="Guid.Empty"/>.
/// Como atributo se valida junto con los demás campos, así el formulario muestra todos sus errores a la vez (#389).
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class IdElegidoAttribute : ValidationAttribute
{
    /// <inheritdoc/>
    public override bool IsValid(object? value) => value is Guid id && id != Guid.Empty;
}
