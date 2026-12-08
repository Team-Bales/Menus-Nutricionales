using FluentValidation;
using Menus.Domain.Entidades;

namespace Menus.Application.Comunicados;

/// <summary>Reglas de forma de un comunicado, comunes al alta y a la edición (ADR-010, §3).</summary>
internal static class ReglasDeComunicado
{
    public static void Titulo<T>(this IRuleBuilderInitial<T, string> regla)
        => regla
            .NotEmpty().WithMessage("El título es obligatorio.")
            .MaximumLength(Comunicado.TituloMaximo).WithMessage($"El título no puede exceder {Comunicado.TituloMaximo} caracteres.");

    public static void Texto<T>(this IRuleBuilderInitial<T, string> regla)
        => regla
            .NotEmpty().WithMessage("El texto es obligatorio.")
            .MaximumLength(Comunicado.TextoMaximo).WithMessage($"El texto no puede exceder {Comunicado.TextoMaximo} caracteres.");

    // Por nombre exacto: Enum.TryParse aceptaría también el número.
    public static void Destinatario<T>(this IRuleBuilderInitial<T, string> regla)
        => regla
            .Must(valor => Enum.GetNames<DestinatarioDeComunicado>().Contains(valor))
            .WithMessage("El destinatario debe ser Todos, Personal o Pacientes.");
}

internal sealed class PublicarComunicadoValidator : AbstractValidator<PublicarComunicadoCommand>
{
    public PublicarComunicadoValidator()
    {
        RuleFor(c => c.Titulo).Titulo();
        RuleFor(c => c.Texto).Texto();
        RuleFor(c => c.Destinatario).Destinatario();
    }
}

internal sealed class EditarComunicadoValidator : AbstractValidator<EditarComunicadoCommand>
{
    public EditarComunicadoValidator()
    {
        RuleFor(c => c.Titulo).Titulo();
        RuleFor(c => c.Texto).Texto();
        RuleFor(c => c.Destinatario).Destinatario();
    }
}
