using System.Globalization;
using System.Text.RegularExpressions;

namespace Menus.Application.IA.Orquestacion;

/// <summary>
/// Implementación definitiva de <see cref="IAuditorDePrompt"/> (#326): la red de seguridad que revisa el prompt
/// antes de enviarlo al proveedor (contrato de IA §5.3).
/// </summary>
/// <remarks>
/// <para>
/// Revisa <see cref="PromptIA.Sistema"/> y <see cref="PromptIA.Usuario"/> (pregunta del nutricionista incluida) y
/// aborta antes del proveedor con <see cref="AsistenteIANoDisponibleException"/> si encuentra:
/// <list type="bullet">
/// <item>cualquier <c>Guid</c>;</item>
/// <item>el nombre o la <c>SalaNombre</c> de cualquier paciente del caso, sin distinguir mayúsculas y tras ignorar
/// valores en blanco;</item>
/// <item>la edad exacta solo en forma «<c>N años</c>», con límite de dígitos para no confundirla con cifras
/// legítimas de los bloques;</item>
/// <item>algo con forma de clave o token (<c>sk-…</c>, <c>Bearer …</c>, <c>Authorization</c>).</item>
/// </list>
/// El mensaje de la excepción no repite el valor detectado, y no se escribe nada del prompt en logs.
/// </para>
/// </remarks>
internal sealed partial class AuditorDePrompt : IAuditorDePrompt
{
    /// <summary>Mensaje de la excepción: no repite el dato encontrado.</summary>
    internal const string Mensaje = "El texto para la IA contiene datos que no pueden salir del servidor.";

    /// <inheritdoc />
    public void Auditar(PromptIA prompt, ContextoDeCaso caso)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(caso);
        var texto = prompt.Sistema + "\n" + prompt.Usuario;

        var prohibido = UnGuid().IsMatch(texto)
            || FormaDeClave().IsMatch(texto)
            || caso.Pacientes.Any(p =>
                (!string.IsNullOrWhiteSpace(p.Nombre)
                    && texto.Contains(p.Nombre.Trim(), StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(p.SalaNombre)
                    && texto.Contains(p.SalaNombre.Trim(), StringComparison.OrdinalIgnoreCase))
                || (p.Edad >= 0
                    && Regex.IsMatch(texto, string.Create(CultureInfo.InvariantCulture, $@"(?<!\d){p.Edad}\s*años"), RegexOptions.IgnoreCase)));

        if (prohibido)
        {
            throw new AsistenteIANoDisponibleException(Mensaje);
        }
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex UnGuid();

    [GeneratedRegex(@"\bsk-[A-Za-z0-9_\-]{8,}|\bBearer\s+\S+|\bAuthorization\b", RegexOptions.IgnoreCase)]
    private static partial Regex FormaDeClave();
}
