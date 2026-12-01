using Menus.Application.IA;
using Microsoft.Extensions.Options;

namespace Menus.Api.IA;

/// <summary>
/// Valida al arrancar que un proveedor de IA externo tenga aceptados los términos de uso (#333, contrato de IA §8.1).
/// </summary>
/// <remarks>
/// <para>
/// Es un <see cref="IValidateOptions{TOptions}"/> y no un <c>.Validate(…)</c> con un mensaje fijo, para que la
/// excepción de arranque (<see cref="OptionsValidationException"/>) diga qué término falta: el mensaje lo arma
/// <see cref="ValidadorDeConfiguracionIA.TryValidar"/>.
/// </para>
/// <para>
/// La sección <c>IA</c> la enlaza <c>AddInfrastructure</c> (#323), que además comprueba el modelo, la URL y el tiempo
/// de espera. Aquí solo se valida, para que la configuración de IA no se enlace dos veces.
/// </para>
/// </remarks>
internal sealed class ValidacionDeTerminosIA : IValidateOptions<IAOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, IAOptions options)
        => ValidadorDeConfiguracionIA.TryValidar(options, out var error)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(error!);
}
