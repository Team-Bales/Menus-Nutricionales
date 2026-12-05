using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Menus.Application.IA.Orquestacion;

/// <summary>
/// Implementación definitiva de <see cref="IAuditorDePrompt"/> (#326): la red de seguridad que revisa el prompt
/// antes de enviarlo al proveedor (contrato de IA §5.4).
/// </summary>
/// <remarks>
/// <para>
/// Revisa <see cref="PromptIA.Sistema"/> y <see cref="PromptIA.Usuario"/> (pregunta del nutricionista incluida) y
/// aborta antes del proveedor con <see cref="AsistenteIANoDisponibleException"/> si encuentra:
/// <list type="bullet">
/// <item>cualquier <c>Guid</c>;</item>
/// <item>el <b>nombre completo</b> de cualquier paciente del caso, en todo el prompt (sistema + usuario), sin distinguir mayúsculas ni tildes;</item>
/// <item>el <b>nombre o los apellidos sueltos</b> de cualquier paciente del caso, <b>solo en la pregunta libre del nutricionista</b>,
/// sin distinguir mayúsculas ni tildes (la eñe conserva su identidad), solo como palabras completas e ignorando partículas como «de», «la», «del»;</item>
/// <item>el nombre de la <c>SalaNombre</c> de cualquier paciente del caso, en todo el prompt, sin distinguir mayúsculas ni tildes,
/// como palabra completa (límites que admiten paréntesis, corchetes, guiones y otros separadores no alfanuméricos);</item>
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

        var textoCompleto = prompt.Sistema + "\n" + prompt.Usuario;
        const string marcaPregunta = "\nPregunta del nutricionista: ";
        var inicioPregunta = prompt.Usuario.IndexOf(marcaPregunta, StringComparison.Ordinal);
        var pregunta = inicioPregunta >= 0 ? prompt.Usuario[(inicioPregunta + marcaPregunta.Length)..] : null;

        var prohibido = UnGuid().IsMatch(textoCompleto)
            || FormaDeClave().IsMatch(textoCompleto)
            || caso.Pacientes.Any(p =>
                ContieneNombreCompleto(textoCompleto, p)
                || (pregunta is not null && ContieneNombreOApellidoSueltos(pregunta, p))
                || ContieneSala(textoCompleto, p)
                || ContieneEdadExacta(textoCompleto, p));

        if (prohibido)
        {
            throw new AsistenteIANoDisponibleException(Mensaje);
        }
    }

    /// <summary>
    /// Comprueba si el texto contiene el <b>nombre completo</b> del paciente.
    /// Se aplica en <b>todo el prompt</b> (sistema + usuario).
    /// Coincidencia exacta normalizada (sin mayúsculas ni tildes), como subcadena.
    /// </summary>
    private static bool ContieneNombreCompleto(string texto, PacienteSnapshot paciente)
    {
        if (string.IsNullOrWhiteSpace(paciente.Nombre) || ObtenerPartesNombre(paciente.Nombre).Count == 0)
        {
            return false;
        }

        var nombreNormalizado = NormalizarParaComparacion(paciente.Nombre.Trim());
        var textoNormalizado = NormalizarParaComparacion(texto);
        return textoNormalizado.Contains(nombreNormalizado, StringComparison.Ordinal);
    }

    /// <summary>
    /// Comprueba si el texto contiene el nombre o algún apellido suelto del paciente.
    /// <b>Solo se aplica a la pregunta libre del nutricionista</b>, no a los bloques de datos del sistema.
    /// Solo coincide con palabras completas, sin distinguir mayúsculas ni tildes (con ñ preservada),
    /// e ignora partículas como «de», «la», «del».
    /// </summary>
    private static bool ContieneNombreOApellidoSueltos(string textoUsuario, PacienteSnapshot paciente)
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

        var textoNormalizado = NormalizarParaComparacion(textoUsuario);

        // Un solo patrón con alternancia compila una vez por llamada en lugar de un regex por parte.
        var patron = $@"\b({string.Join("|", partes.Select(p => Regex.Escape(NormalizarParaComparacion(p))))})\b";
        return Regex.IsMatch(textoNormalizado, patron, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Obtiene las partes significativas del nombre (nombre y apellidos), quitando partículas.
    /// Separa por espacios, tabulaciones, saltos de línea, <b>guiones</b> y <b>apóstrofos</b>.
    /// </summary>
    private static List<string> ObtenerPartesNombre(string nombreCompleto)
    {
        var partes = new List<string>();

        // Separadores: espacios en blanco, guiones y apóstrofos
        var separadores = new[] { ' ', '\t', '\n', '\r', '-', '\'', '’' };
        var palabras = nombreCompleto.Trim().Split(separadores, StringSplitOptions.RemoveEmptyEntries);

        foreach (var palabra in palabras)
        {
            var limpia = palabra.Trim();
            if (!Particulas.Contains(limpia))
            {
                partes.Add(limpia);
            }
        }

        return partes;
    }

    /// <summary>
    /// Normaliza una cadena para comparación: pasa a minúsculas y quita diacríticos (tildes),
    /// <b>preservando la eñe (ñ/Ñ)</b> que no se convierte en n.
    /// </summary>
    private static string NormalizarParaComparacion(string texto)
    {
        // Protege la eñe antes de normalizar: ñ → \u0001, Ñ → \u0002 (caracteres de control no usados)
        var conEñeProtegida = texto.Replace("ñ", "\u0001").Replace("Ñ", "\u0002");

        // FormD descompone caracteres con diacríticos en carácter base + diacrítico
        var normalizado = conEñeProtegida.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalizado.Length);

        foreach (var c in normalizado)
        {
            // Categoria Unicode Mn = Mark, Non-spacing (diacríticos)
            var categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        // Restaura la eñe y compone
        var resultado = sb.ToString()
            .Replace("\u0001", "ñ")
            .Replace("\u0002", "Ñ")
            .Normalize(NormalizationForm.FormC)
            .ToLowerInvariant();

        return resultado;
    }

    /// <summary>
    /// Comprueba si <paramref name="parte"/> aparece como palabra completa en <paramref name="texto"/>.
    /// Usa límites de palabra extendidos que admiten paréntesis, corchetes, guiones y otros separadores
    /// no alfanuméricos al final/inicio del nombre (ej. "Sala B (norte)").
    /// </summary>
    private static bool EsPalabraCompletaExtendida(string texto, string parte)
    {
        // Solo letras, números o guion bajo prolongan una palabra; cualquier otro carácter la delimita.
        var patron = $@"(?<![\p{{L}}\p{{N}}_]){Regex.Escape(parte)}(?![\p{{L}}\p{{N}}_])";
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
        return EsPalabraCompletaExtendida(textoNormalizado, salaNormalizada);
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
