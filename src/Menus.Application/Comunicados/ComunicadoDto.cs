using Menus.Domain.Entidades;

namespace Menus.Application.Comunicados;

/// <summary>Un comunicado de la prensa interna (#513).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Titulo">Título.</param>
/// <param name="Texto">Cuerpo.</param>
/// <param name="Destinatario">«Todos», «Personal» o «Pacientes».</param>
/// <param name="FechaPublicacion">Cuándo se publicó (UTC).</param>
/// <param name="FechaRetiro">Cuándo se retiró (UTC), o nulo si sigue vigente.</param>
/// <param name="PublicadoPor">Correo de quien lo publicó; solo viaja en la lista de administración.</param>
public sealed record ComunicadoDto(
    Guid Id,
    string Titulo,
    string Texto,
    string Destinatario,
    DateTime FechaPublicacion,
    DateTime? FechaRetiro,
    string? PublicadoPor)
{
    internal static ComunicadoDto Desde(Comunicado comunicado, string? publicadoPor = null)
        => new(
            comunicado.Id,
            comunicado.Titulo,
            comunicado.Texto,
            comunicado.Destinatario.ToString(),
            comunicado.FechaPublicacion,
            comunicado.FechaRetiro,
            publicadoPor);
}
