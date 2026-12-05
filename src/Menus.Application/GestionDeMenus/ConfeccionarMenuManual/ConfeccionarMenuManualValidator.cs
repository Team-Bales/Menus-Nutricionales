using FluentValidation;

namespace Menus.Application.GestionDeMenus.ConfeccionarMenuManual;

/// <summary>Forma de la entrada de <see cref="ConfeccionarMenuManualCommand"/> (ADR-010, §3).</summary>
internal sealed class ConfeccionarMenuManualValidator : AbstractValidator<ConfeccionarMenuManualCommand>
{
    public ConfeccionarMenuManualValidator()
    {
        RuleFor(c => c.DietaId).NotEmpty().WithMessage("La dieta es obligatoria.");

        RuleFor(c => c.ItemIds).NotNull().NotEmpty()
            .WithMessage("El menú debe incluir al menos un ítem.");

        RuleForEach(c => c.ItemIds)
            .NotEmpty().WithMessage("Un ítem no puede ser un identificador vacío.")
            .When(c => c.ItemIds is not null);

        RuleFor(c => c.ItemIds)
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("No se puede repetir un ítem en el menú.")
            .When(c => c.ItemIds is not null);

        RuleFor(c => c.MenuRechazadoId)
            .NotEqual(Guid.Empty).WithMessage("El menú rechazado no puede ser un identificador vacío.")
            .When(c => c.MenuRechazadoId.HasValue);
    }
}
