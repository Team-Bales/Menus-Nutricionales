using FluentValidation;
using Menus.Application.Comun;
using Menus.Application.GestionDeMenus;
using Menus.Application.IA.Orquestacion;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.IA.ConsultarIA;

/// <summary>
/// Un nutricionista pide una tarea de IA sobre una valoración (#330; la ruta es <c>POST /api/ia/consultas</c>, del
/// #331, §11.1).
/// </summary>
/// <param name="Tarea">La tarea.</param>
/// <param name="ValoracionId">La valoración que identifica el caso.</param>
/// <param name="Bloques">Las fuentes elegidas; vacía o nula, las de la tarea (§4).</param>
/// <param name="Pregunta">Pregunta libre: solo en <see cref="TareaIA.ExplicarAnalisis"/> y <see cref="TareaIA.SugerirAcciones"/>.</param>
public sealed record ConsultarIAQuery(
    TareaIA Tarea,
    Guid ValoracionId,
    IReadOnlyList<string>? Bloques,
    string? Pregunta) : IQuery<RespuestaIADto>;

/// <summary>Manejador de <see cref="ConsultarIAQuery"/>.</summary>
/// <remarks>
/// La puede usar cualquier nutricionista, igual que leer la valoración (matriz RBAC). La IA solo recibe datos ya
/// transformados, así que no sería coherente que fuera más estricta que ver los datos crudos (decisión del #330). La
/// API la limita con su política (#331), y aquí se vuelve a comprobar.
/// </remarks>
internal sealed class ConsultarIAHandler(
    IValoracionRepository valoraciones,
    IMenuRepository menus,
    IIdentidadAutenticada identidad,
    INutricionistaRepository nutricionistas,
    ExplicadorIA explicador) : IHandler<ConsultarIAQuery, RespuestaIADto>
{
    /// <exception cref="AccesoDenegadoException">
    /// Si quien la pide no es un nutricionista, o si el nutricionista no está autorizado para la dieta del menú
    /// de la valoración (RF-07).
    /// </exception>
    /// <exception cref="NoEncontradoException">Si la valoración o su menú no existen.</exception>
    public async Task<RespuestaIADto> HandleAsync(ConsultarIAQuery solicitud, CancellationToken ct)
    {
        if (identidad.Rol != RolesUsuario.Nutricionista)
        {
            throw new AccesoDenegadoException("Solo un nutricionista consulta la IA.");
        }

        var valoracion = await valoraciones.GetByIdAsync(solicitud.ValoracionId, ct)
            ?? throw new NoEncontradoException("valoración", solicitud.ValoracionId);

        var menu = await menus.GetByIdAsync(valoracion.MenuId, ct)
            ?? throw new NoEncontradoException("menú", valoracion.MenuId);

        await AutorizacionPorDieta.ComprobarAsync(identidad, nutricionistas, menu.DietaId, ct);

        return await explicador.ConsultarAsync(solicitud.Tarea, valoracion, solicitud.Bloques, solicitud.Pregunta, ct);
    }
}

/// <summary>Validación de <see cref="ConsultarIAQuery"/> (§11.1): una entrada inválida responde 422.</summary>
/// <remarks>Que cada fuente exista lo comprueba <see cref="ExplicadorIA"/>, que conoce los proveedores.</remarks>
internal sealed class ConsultarIAValidator : AbstractValidator<ConsultarIAQuery>
{
    /// <summary>Largo máximo de la pregunta (§11.1).</summary>
    internal const int LargoMaximoDePregunta = 500;

    /// <summary>Crea las reglas.</summary>
    public ConsultarIAValidator()
    {
        RuleFor(c => c.Tarea).IsInEnum().WithMessage("La tarea no es válida.");
        RuleFor(c => c.ValoracionId).NotEmpty().WithMessage("Falta la valoración.");
        RuleForEach(c => c.Bloques).NotEmpty().WithMessage("Una fuente no puede estar vacía.");
        RuleFor(c => c.Pregunta)
            .MaximumLength(LargoMaximoDePregunta)
            .WithMessage($"La pregunta no puede superar los {LargoMaximoDePregunta} caracteres.");
        RuleFor(c => c.Pregunta)
            .Must(string.IsNullOrWhiteSpace)
            .When(c => c.Tarea == TareaIA.GuionParaPaciente)
            .WithMessage("El guion para el paciente no admite pregunta.");
    }
}
