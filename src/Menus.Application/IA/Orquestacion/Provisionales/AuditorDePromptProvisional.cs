using System.Globalization;
using System.Text.RegularExpressions;

namespace Menus.Application.IA.Orquestacion.Provisionales;

/// <summary>
/// Versión provisional de <see cref="IAuditorDePrompt"/> hasta el #326 (decisión del #330): las comprobaciones del
/// §5.3 que se pueden hacer con lo que trae el caso.
/// </summary>
/// <remarks>
/// <para>
/// Aborta si el prompt (sistema o usuario, con la pregunta incluida) contiene:
/// <list type="bullet">
/// <item>un <c>Guid</c>;</item>
/// <item>el nombre de un paciente del caso, sin distinguir mayúsculas;</item>
/// <item>su edad exacta escrita como edad («34 años»). Se busca con «años» y no el número suelto, porque el número solo
/// también puede ser una cifra legítima de un bloque;</item>
/// <item>algo con forma de clave o token (<c>sk-…</c>, <c>Bearer …</c>, <c>Authorization</c>).</item>
/// </list>
/// </para>
/// <para>
/// La sala no se busca por su nombre, porque <see cref="PacienteSnapshot"/> solo trae su id, que ya cubre la búsqueda
/// de <c>Guid</c>. El #326 puede agregar el nombre de la sala.
/// </para>
/// </remarks>
internal sealed partial class AuditorDePromptProvisional : IAuditorDePrompt
{
    /// <summary>Mensaje de la excepción: no repite el dato encontrado.</summary>
    internal const string Mensaje = "El texto para la IA contiene datos que no pueden salir del servidor.";

    /// <inheritdoc />
    public void Auditar(PromptIA prompt, ContextoDeCaso caso)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(caso);
        var texto = prompt.Sistema + "\n" + prompt.Usuario;

        var prohibido = UnGuid().IsMatch(texto) || FormaDeClave().IsMatch(texto) || caso.Pacientes.Any(p =>
            (!string.IsNullOrWhiteSpace(p.Nombre) && texto.Contains(p.Nombre.Trim(), StringComparison.OrdinalIgnoreCase))
            || Regex.IsMatch(texto, string.Create(CultureInfo.InvariantCulture, $@"(?<!\d){p.Edad}\s*años"), RegexOptions.IgnoreCase));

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
