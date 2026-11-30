namespace Menus.Application.IA;

using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// Comprueba, después del modelo, que la respuesta de la IA solo dice cifras que estaban en la entrada
/// (contrato de IA §6, punto 2; issue #327). Es determinista y no depende de ningún servicio.
/// </summary>
/// <remarks>
/// <para>
/// Una cifra de la respuesta es válida si coincide con alguna cifra permitida: los valores de
/// <c>Cifras</c> de los bloques y los números que aparecen en sus <c>Resumen</c>, que es el texto que recibió
/// el modelo. La comparación tolera el redondeo a los decimales que se escribieron: «46» vale para 45,6 y «45,7»
/// para 45,68 (como mucho, media unidad de la última cifra escrita). Se compara el valor absoluto, porque el signo
/// suele ir en palabras («bajó 0,5»).
/// </para>
/// <para>
/// Formatos que se reconocen:
/// <list type="bullet">
/// <item>decimales con coma o con punto («3,5», «3.5»), también sin cero inicial («,5» es 0,5);</item>
/// <item>separador de miles («1.234,5», «1,234.5»); si un número admite dos lecturas («1.234»), basta con que
/// coincida una;</item>
/// <item>porcentajes («45 %», «45%», «45 por ciento»): valen para la cifra 45 y para 0,45, porque las tasas se
/// pueden guardar en las dos escalas.</item>
/// </list>
/// </para>
/// <para>
/// Números que se ignoran porque no son cifras de los datos:
/// <list type="bullet">
/// <item>marcadores de lista al principio de una línea («1.», «2)»);</item>
/// <item>ordinales («1.º», «2ª», «3er», «2do») y números tras «paso», «punto», «opción», «sección» o
/// «recomendación» («Paso 2»);</item>
/// <item>números pegados a una letra o unidos por guion a una palabra, que son códigos y no cifras: las
/// referencias opacas de pacientes («P1»), nombres de fuentes («reporte-4») o de nutrientes («B12»).</item>
/// </list>
/// </para>
/// <para>
/// Los números escritos con letras («tres») no se detectan. Una fecha o un año absolutos que no estén en la
/// entrada se rechazan: la entrada solo lleva fechas relativas (§5). Los miles separados por espacio («1 234»)
/// se leen como dos números, y los dígitos de otros sistemas («٤٥», «４５») no se interpretan: en los dos casos la
/// cifra se rechaza, que es lo seguro.
/// </para>
/// </remarks>
public static partial class VerificadorDeCifras
{
    /// <summary>Holgura relativa para errores de coma flotante al comparar con la tolerancia de redondeo.</summary>
    private const double HolguraRelativa = 1e-9;

    /// <summary>
    /// Verifica que cada cifra de <paramref name="respuesta"/> aparezca en la entrada del modelo.
    /// </summary>
    /// <param name="respuesta">Texto devuelto por el modelo.</param>
    /// <param name="cifras">Valores de <c>Cifras</c> de los bloques usados. Los no finitos se ignoran.</param>
    /// <param name="textosDeEntrada">
    /// <c>Resumen</c> de los bloques usados: sus números también cuentan como permitidos. Opcional.
    /// </param>
    /// <returns>
    /// El resultado: confiable si todas las cifras de la respuesta están permitidas, y la lista de las que no lo
    /// están, tal como aparecen en el texto.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="respuesta"/> o <paramref name="cifras"/> es nulo.</exception>
    public static ResultadoDeVerificacion Verificar(
        string respuesta,
        IEnumerable<double> cifras,
        IEnumerable<string>? textosDeEntrada = null)
    {
        ArgumentNullException.ThrowIfNull(respuesta);
        ArgumentNullException.ThrowIfNull(cifras);

        var permitidas = cifras.Where(double.IsFinite).Select(Math.Abs).ToList();
        foreach (var texto in textosDeEntrada ?? [])
        {
            if (texto is null)
            {
                continue;
            }

            foreach (var numero in ExtraerNumeros(texto, ignorarNoCifras: false))
            {
                permitidas.AddRange(numero.Grupos.SelectMany(g => g).Select(l => l.Valor));
            }
        }

        var noVerificadas = ExtraerNumeros(respuesta, ignorarNoCifras: true)
            .Where(numero => !numero.Grupos.All(grupo => grupo.Any(lectura => permitidas.Any(p => Coincide(p, lectura)))))
            .Select(numero => numero.Texto)
            .ToList();

        // Dígitos de otros sistemas («٤٥», «４５»): no se interpretan, así que no se pueden verificar.
        noVerificadas.AddRange(DigitosNoAscii().Matches(respuesta).Select(m => m.Value));

        return new ResultadoDeVerificacion(noVerificadas);
    }

    /// <summary>
    /// Una cifra permitida coincide con una lectura si redondeada a los decimales escritos da ese valor.
    /// </summary>
    private static bool Coincide(double permitida, Lectura lectura)
    {
        var tolerancia = 0.5 * Math.Pow(10, -lectura.Decimales);
        return Math.Abs(permitida - lectura.Valor) <= tolerancia * (1 + HolguraRelativa);
    }

    /// <summary>Extrae los números de un texto con todas sus lecturas posibles.</summary>
    /// <param name="texto">Texto a recorrer.</param>
    /// <param name="ignorarNoCifras">
    /// Si es verdadero, omite marcadores de lista, ordinales y códigos (ver la documentación de la clase).
    /// </param>
    private static IEnumerable<NumeroEncontrado> ExtraerNumeros(string texto, bool ignorarNoCifras)
    {
        foreach (Match coincidencia in PatronNumero().Matches(texto))
        {
            if (ignorarNoCifras && NoEsCifra(texto, coincidencia))
            {
                continue;
            }

            var grupos = Grupos(coincidencia.Value);
            if (EsPorcentaje(texto, coincidencia.Index + coincidencia.Length))
            {
                grupos = grupos
                    .Select(g => (IReadOnlyList<Lectura>)[.. g, .. g.Select(l => new Lectura(l.Valor / 100, l.Decimales + 2))])
                    .ToList();
            }

            yield return new NumeroEncontrado(coincidencia.Value, grupos);
        }
    }

    /// <summary>Decide si un número es un marcador de lista, un ordinal o parte de un código.</summary>
    private static bool NoEsCifra(string texto, Match numero)
    {
        var inicio = numero.Index;
        var fin = inicio + numero.Length;

        // Pegado a una letra por delante («P1», «B12») o unido por guion a una palabra («reporte-4»).
        if (inicio > 0 && char.IsLetter(texto[inicio - 1]))
        {
            return true;
        }

        if (inicio > 1 && texto[inicio - 1] is '-' or '_' && char.IsLetter(texto[inicio - 2]))
        {
            return true;
        }

        // Ordinales: «1.º», «2ª», «3er», «2do».
        if (SufijoOrdinal().IsMatch(texto[fin..]))
        {
            return true;
        }

        // Numeración en palabras: «Paso 2», «punto 3», «opción 1».
        if (PalabraOrdinalDelante().IsMatch(texto[..inicio]))
        {
            return true;
        }

        // Marcador de lista: solo espacios entre el principio de la línea y el número, y detrás «. » o «) ».
        var inicioDeLinea = inicio == 0 ? 0 : texto.LastIndexOf('\n', inicio - 1) + 1;
        return string.IsNullOrWhiteSpace(texto[inicioDeLinea..inicio]) && MarcadorDeLista().IsMatch(texto[fin..]);
    }

    /// <summary>Indica si tras el número viene un signo de porcentaje o «por ciento».</summary>
    private static bool EsPorcentaje(string texto, int fin) => Porcentaje().IsMatch(texto[fin..]);

    /// <summary>
    /// Devuelve los grupos de un número: uno solo con sus lecturas alternativas si el formato se reconoce, o un
    /// grupo por cada tramo de dígitos si no se reconoce. Para verificar el número tienen que coincidir todos.
    /// </summary>
    private static IReadOnlyList<IReadOnlyList<Lectura>> Grupos(string numero)
    {
        var lecturas = Lecturas(numero).ToList();
        return lecturas.Count > 0
            ? [lecturas]
            : numero.Split('.', ',').Select(parte => (IReadOnlyList<Lectura>)[new Lectura(Leer(parte), 0)]).ToList();
    }

    /// <summary>
    /// Devuelve las lecturas posibles de un número escrito con coma, punto o separador de miles, o ninguna si el
    /// formato no se reconoce.
    /// </summary>
    private static IEnumerable<Lectura> Lecturas(string numero)
    {
        // «,5» o «.5»: decimal sin cero inicial.
        if (numero[0] is '.' or ',')
        {
            numero = "0" + numero;
        }

        var separadores = numero.Where(c => c is '.' or ',').ToList();
        if (separadores.Count == 0)
        {
            yield return new Lectura(Leer(numero), 0);
            yield break;
        }

        var partes = numero.Split('.', ',');
        if (separadores.Count == 1)
        {
            var decimales = partes[1].Length;
            yield return new Lectura(Leer($"{partes[0]}.{partes[1]}"), decimales);

            // «1.234» o «1,234» también pueden ser miles (no «0,456»).
            if (decimales == 3 && partes[0].Length <= 3 && partes[0][0] != '0')
            {
                yield return new Lectura(Leer(partes[0] + partes[1]), 0);
            }

            yield break;
        }

        var ultimo = separadores[^1];
        var todosIguales = separadores.All(s => s == ultimo);
        var gruposDeMiles = partes.Skip(1).Take(partes.Length - (todosIguales ? 1 : 2)).All(p => p.Length == 3);
        if (todosIguales && gruposDeMiles && partes[^1].Length == 3)
        {
            // «1.234.567»: solo miles.
            yield return new Lectura(Leer(string.Concat(partes)), 0);
            yield break;
        }

        if (!todosIguales && gruposDeMiles && separadores.Take(separadores.Count - 1).All(s => s != ultimo))
        {
            // «1.234,5» o «1,234.5»: el último separador es el decimal.
            var entera = string.Concat(partes[..^1]);
            yield return new Lectura(Leer($"{entera}.{partes[^1]}"), partes[^1].Length);
            yield break;
        }

        // Formato que no se reconoce («1.23.4»): sin lecturas; cada tramo se verifica por separado.
    }

    /// <summary>Convierte a número un texto con punto decimal.</summary>
    private static double Leer(string numero) => double.Parse(numero, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    /// <summary>
    /// Dígitos ASCII con separadores internos de coma o punto («3», «3,5», «1.234,5»), o un decimal sin cero
    /// inicial («,5») al principio del texto o tras un espacio o un paréntesis. Pegado a una palabra («ítems.5») el
    /// punto es de la frase y el número se lee sin él.
    /// </summary>
    [GeneratedRegex(@"(?<=^|[\s(])[.,][0-9]+|[0-9]+(?:[.,][0-9]+)*")]
    private static partial Regex PatronNumero();

    /// <summary>Dígitos decimales que no son ASCII: árabes, de ancho completo, etc.</summary>
    [GeneratedRegex(@"[\p{Nd}-[0-9]]+")]
    private static partial Regex DigitosNoAscii();

    /// <summary>Sufijo de ordinal justo tras el número: «.º», «º», «ª», «er», «do»… (no «°», que es de grados).</summary>
    [GeneratedRegex(@"^(?:\.?[ºª]|(?:er|ra|ro|do|da|to|ta|vo|va|no|na|mo|ma)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex SufijoOrdinal();

    /// <summary>Marcador de lista: un punto o un paréntesis seguido de espacio.</summary>
    [GeneratedRegex(@"^[.)]\s")]
    private static partial Regex MarcadorDeLista();

    /// <summary>Palabra de numeración justo antes del número: «paso 2», «punto 3», «opción 1».</summary>
    [GeneratedRegex(@"\b(?:paso|punto|opci[oó]n|secci[oó]n|recomendaci[oó]n)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex PalabraOrdinalDelante();

    /// <summary>Porcentaje tras el número: «%», « %» o «por ciento».</summary>
    [GeneratedRegex(@"^\s*(?:%|por\s*ciento)", RegexOptions.IgnoreCase)]
    private static partial Regex Porcentaje();

    /// <summary>Un número del texto y sus grupos de lecturas posibles.</summary>
    private sealed record NumeroEncontrado(string Texto, IReadOnlyList<IReadOnlyList<Lectura>> Grupos);

    /// <summary>Una lectura de un número: su valor absoluto y cuántos decimales se escribieron.</summary>
    private sealed record Lectura(double Valor, int Decimales);
}

/// <summary>Resultado de <see cref="VerificadorDeCifras.Verificar"/>.</summary>
public sealed record ResultadoDeVerificacion
{
    /// <summary>Crea el resultado a partir de las cifras que no se pudieron verificar.</summary>
    /// <param name="cifrasNoVerificadas">Cifras de la respuesta que no están en la entrada. No nulo.</param>
    /// <exception cref="ArgumentNullException"><paramref name="cifrasNoVerificadas"/> es nulo.</exception>
    public ResultadoDeVerificacion(IReadOnlyList<string> cifrasNoVerificadas)
    {
        ArgumentNullException.ThrowIfNull(cifrasNoVerificadas);
        CifrasNoVerificadas = [.. cifrasNoVerificadas];
    }

    /// <summary>
    /// Verdadero si todas las cifras de la respuesta están en la entrada. Si es falso, la respuesta se descarta
    /// (contrato §6).
    /// </summary>
    public bool EsConfiable => CifrasNoVerificadas.Count == 0;

    /// <summary>Cifras de la respuesta que no están en la entrada, tal como aparecen en el texto.</summary>
    public IReadOnlyList<string> CifrasNoVerificadas { get; }
}
