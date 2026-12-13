using System.Globalization;

namespace Menus.Client;

/// <summary>Formato de porcentajes y decimales en es-ES (coma decimal, punto de millares y espacio antes del
/// porcentaje) con cualquier idioma del navegador.</summary>
/// <remarks>
/// Se construye un <see cref="NumberFormatInfo"/> a mano en lugar de <c>new CultureInfo("es-ES")</c>: así no depende
/// de que el cliente Blazor WebAssembly haya cargado datos de globalización ICU ni se rompe el arranque cuando el
/// runtime WASM solo trae la cultura invariable (#473, ver commit que lo documenta).
/// </remarks>
internal static class FormatoEsEs
{
    private static readonly NumberFormatInfo EsEs = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberNegativePattern = 1,
        PercentDecimalSeparator = ",",
        PercentGroupSeparator = ".",
        PercentPositivePattern = 0,
        PercentSymbol = "%",
        PercentNegativePattern = 0,
    };

    /// <summary>Porcentaje con enteros, p. ej. <c>55 %</c>.</summary>
    public static string Porcentaje(double valor) => valor.ToString("P0", EsEs);

    /// <summary>Porcentaje con enteros, p. ej. <c>55 %</c>.</summary>
    public static string Porcentaje(decimal valor) => ((double)valor).ToString("P0", EsEs);

    /// <summary>Porcentaje con un decimal cuando lo tiene, p. ej. <c>55,5 %</c>.</summary>
    public static string PorcentajeConUnDecimal(double valor) => valor.ToString("P1", EsEs);

    /// <summary>Decimal con hasta dos decimales, p. ej. <c>0,5</c>.</summary>
    public static string Decimal(double valor) => valor.ToString("0.##", EsEs);

    /// <summary>Decimal con hasta dos decimales, p. ej. <c>0,5</c>.</summary>
    public static string Decimal(decimal valor) => ((double)valor).ToString("0.##", EsEs);

    /// <summary>Decimal con signo explícito y hasta dos decimales, p. ej. <c>+0,5</c> o <c>-0,25</c>.</summary>
    public static string DecimalConSigno(double valor) => valor.ToString("+0.##;-0.##;0", EsEs);

    /// <summary>Decimal con signo explícito y hasta dos decimales, p. ej. <c>+0,5</c> o <c>-0,25</c>.</summary>
    public static string DecimalConSigno(decimal valor) => ((double)valor).ToString("+0.##;-0.##;0", EsEs);

    /// <summary>Porcentaje ya calculado (p. ej. 75 para 75 %) con un decimal y el símbolo %,
    /// p. ej. <c>75,5 %</c>.</summary>
    public static string PorcentajeCalculado(double valor) => valor.ToString("0.#", EsEs) + " %";

    /// <summary>Porcentaje ya calculado (p. ej. 75 para 75 %) con un decimal y el símbolo %,
    /// p. ej. <c>75,5 %</c>.</summary>
    public static string PorcentajeCalculado(decimal valor) => ((double)valor).ToString("0.#", EsEs) + " %";
}
