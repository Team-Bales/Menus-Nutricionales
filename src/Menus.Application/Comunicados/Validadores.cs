using FluentValidation;
using Menus.Domain.Entidades;

namespace Menus.Application.Comunicados;

/// <summary>Reglas de forma de un comunicado, comunes al alta y a la edición (ADR-010, §3).</summary>
internal static class ReglasDeComunicado
{
    // El largo se mide ya recortado, como hace el dominio (Comunicado.Recortado): los espacios de los extremos no se guardan.
    public static void Titulo<T>(this IRuleBuilderInitial<T, string> regla)
        => regla
            .NotEmpty().WithMessage("El título es obligatorio.")
            .Must(valor => (valor?.Trim().Length ?? 0) <= Comunicado.TituloMaximo).WithMessage($"El título no puede exceder {Comunicado.TituloMaximo} caracteres.");

    public static void Texto<T>(this IRuleBuilderInitial<T, string> regla)
        => regla
            .NotEmpty().WithMessage("El texto es obligatorio.")
            .Must(valor => (valor?.Trim().Length ?? 0) <= Comunicado.TextoMaximo).WithMessage($"El texto no puede exceder {Comunicado.TextoMaximo} caracteres.");

    // Por nombre exacto: Enum.TryParse aceptaría también el número.
    public static void Destinatario<T>(this IRuleBuilderInitial<T, string> regla)
        => regla
            .Must(valor => Enum.GetNames<DestinatarioDeComunicado>().Contains(valor))
            .WithMessage("El destinatario debe ser Todos, Personal o Pacientes.");
}

/// <summary>Forma de la entrada de <see cref="ListarComunicadosQuery"/> (ADR-010, §3).</summary>
internal sealed class ListarComunicadosValidator : AbstractValidator<ListarComunicadosQuery>
{
    public ListarComunicadosValidator()
    {
        // nulo = sin límite; cero o negativo no es un "número de recientes" válido.
        RuleFor(q => q.Recientes).GreaterThan(0).WithMessage("Recientes tiene que ser mayor que cero.");
    }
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
