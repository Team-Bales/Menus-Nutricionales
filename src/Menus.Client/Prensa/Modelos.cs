using System.ComponentModel.DataAnnotations;

namespace Menus.Client.Prensa;

/// <summary>Un comunicado de la prensa interna (#513).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Titulo">Título.</param>
/// <param name="Texto">Cuerpo.</param>
/// <param name="Destinatario">«Todos», «Personal» o «Pacientes».</param>
/// <param name="FechaPublicacion">Cuándo se publicó (UTC).</param>
/// <param name="FechaRetiro">Cuándo se retiró (UTC), o nulo si sigue vigente.</param>
/// <param name="PublicadoPor">Correo de quien lo publicó; solo llega en la lista de administración.</param>
public sealed record Comunicado(
    Guid Id,
    string Titulo,
    string Texto,
    string Destinatario,
    DateTime FechaPublicacion,
    DateTime? FechaRetiro,
    string? PublicadoPor);

/// <summary>Datos del alta y de la edición de un comunicado; los límites coinciden a propósito con los del dominio
/// (`Comunicado.TituloMaximo`/`TextoMaximo`): el cliente no referencia el dominio (ADR-022), así que van repetidos.</summary>
public sealed class ComunicadoFormulario
{
    /// <summary>Título.</summary>
    [Required(ErrorMessage = "El título es obligatorio.")]
    [StringLength(120, ErrorMessage = "El título no puede exceder 120 caracteres.")]
    public string Titulo { get; set; } = string.Empty;

    /// <summary>Cuerpo.</summary>
    [Required(ErrorMessage = "El texto es obligatorio.")]
    [StringLength(2000, ErrorMessage = "El texto no puede exceder 2000 caracteres.")]
    public string Texto { get; set; } = string.Empty;

    /// <summary>«Todos», «Personal» o «Pacientes».</summary>
    public string Destinatario { get; set; } = "Todos";
}
