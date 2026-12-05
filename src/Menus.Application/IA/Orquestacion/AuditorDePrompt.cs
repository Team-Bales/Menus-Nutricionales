using System.Globalization;
using System.Text;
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
/// <item>el nombre o los apellidos sueltos de cualquier paciente del caso, sin distinguir mayúsculas ni tildes,
/// solo como palabras completas e ignorando partículas como «de», «la», «del»;</item>
/// <item>el nombre de la <c>SalaNombre</c> de cualquier paciente del caso, sin distinguir mayúsculas y tras ignorar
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

    /// <summary>Partículas que se ignoran al dividir el nombre en partes.</summary>
    private static readonly HashSet<string> Particulas =
        new(StringComparer.OrdinalIgnoreCase) { "de", "la", "del", "los", "las", "y", "von", "van", "der", "den" };

    /// <inheritdoc />
    public void Auditar(PromptIA prompt, ContextoDeCaso caso)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(caso);
        var texto = prompt.Sistema + "\n" + prompt.Usuario;

        var prohibido = UnGuid().IsMatch(texto)
            || FormaDeClave().IsMatch(texto)
            || caso.Pacientes.Any(p =>
                ContieneNombreOApellido(texto, p)
                || ContieneSala(texto, p)
                || ContieneEdadExacta(texto, p));

        if (prohibido)
        {
            throw new AsistenteIANoDisponibleException(Mensaje);
        }
    }

    /// <summary>
    /// Comprueba si el texto contiene el nombre o algún apellido suelto del paciente.
    /// Solo coincide con palabras completas, sin distinguir mayúsculas ni tildes,
    /// e ignora partículas como «de», «la», «del».
    /// </summary>
    private static bool ContieneNombreOApellido(string texto, PacienteSnapshot paciente)
    {
        if (string.IsNullOrWhiteSpace(paciente.Nombre))
        {
            return false;
        }

        var partes = ObtenerPartesNombre(paciente.Nombre);
        if (partes.Count == 0)
        {
            return false;
        }

        var textoNormalizado = NormalizarParaComparacion(texto);

        // Un solo patrón con alternancia compila una vez por llamada en lugar de un regex por parte.
        var patron = $@"\b({string.Join("|", partes.Select(p => Regex.Escape(NormalizarParaComparacion(p))))})\b";
        return Regex.IsMatch(textoNormalizado, patron, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Obtiene las partes significativas del nombre (nombre y apellidos), quitando partículas.
    /// </summary>
    private static List<string> ObtenerPartesNombre(string nombreCompleto)
    {
        var partes = new List<string>();
        var palabras = nombreCompleto.Trim().Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

        foreach (var palabra in palabras)
        {
            // Split con RemoveEmptyEntries ya descarta los vacíos; solo importa quitar las partículas.
            var limpia = palabra.Trim();
            if (!Particulas.Contains(limpia))
            {
                partes.Add(limpia);
            }
        }

        return partes;
    }

    /// <summary>
    /// Normaliza una cadena para comparación: pasa a minúsculas y quita diacríticos (tildes).
    /// </summary>
    private static string NormalizarParaComparacion(string texto)
    {
        // FormD descompone caracteres con diacríticos en carácter base + diacrítico
        var normalizado = texto.Normalize(NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(normalizado.Length);

        foreach (var c in normalizado)
        {
            // Categoria Unicode Mn = Mark, Non-spacing (diacríticos)
            var categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        // Vuelve a componer y pasa a minúsculas con cultura invariante
        return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    /// <summary>
    /// Comprueba si <paramref name="parte"/> aparece como palabra completa en <paramref name="texto"/>.
    /// Usa límites de palabra (\b) para evitar coincidencias parciales (ej. "Ana" en "banana").
    /// </summary>
    private static bool EsPalabraCompleta(string texto, string parte)
    {
        // Escapa la parte para uso en regex y usa límites de palabra
        var patron = $@"\b{Regex.Escape(parte)}\b";
        return Regex.IsMatch(texto, patron, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static bool ContieneSala(string texto, PacienteSnapshot paciente)
    {
        if (string.IsNullOrWhiteSpace(paciente.SalaNombre))
        {
            return false;
        }

        var salaNormalizada = NormalizarParaComparacion(paciente.SalaNombre.Trim());
        var textoNormalizado = NormalizarParaComparacion(texto);
        return EsPalabraCompleta(textoNormalizado, salaNormalizada);
    }

    private static bool ContieneEdadExacta(string texto, PacienteSnapshot paciente)
    {
        if (paciente.Edad <= 0)
        {
            return false;
        }

        var patron = string.Create(CultureInfo.InvariantCulture, $@"(?<!\d){paciente.Edad}\s*años");
        return Regex.IsMatch(texto, patron, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex UnGuid();

    [GeneratedRegex(@"\bsk-[A-Za-z0-9_\-]{8,}|\bBearer\s+\S+|\bAuthorization\b", RegexOptions.IgnoreCase)]
    private static partial Regex FormaDeClave();
}
