using System.Text.Json;

namespace Menus.Application.IA.Orquestacion;

/// <summary>
/// Convierte el texto del modelo en las partes de <see cref="RespuestaIADto"/> (decisión del #330).
/// </summary>
/// <remarks>
/// El prompt pide un JSON con <c>resumen</c>, <c>secciones</c> y <c>recomendaciones</c>. Se acepta envuelto en un
/// bloque de código («```json … ```») o con texto alrededor, porque los modelos locales lo hacen a menudo. Si no es un
/// JSON con un <c>resumen</c>, el texto entero va al resumen y <see cref="Interpretacion.FormatoEsperado"/> queda en
/// falso, para que el orquestador lo avise.
/// </remarks>
internal static class InterpreteDeRespuesta
{
    /// <summary>Las partes de la respuesta del modelo.</summary>
    /// <param name="Resumen">El resumen, o el texto entero si no vino en el formato pedido.</param>
    /// <param name="Secciones">Las secciones; vacía si no hay.</param>
    /// <param name="Recomendaciones">Las recomendaciones; vacía si no hay.</param>
    /// <param name="FormatoEsperado">Si vino como el JSON pedido.</param>
    internal sealed record Interpretacion(
        string Resumen,
        IReadOnlyList<SeccionDto> Secciones,
        IReadOnlyList<string> Recomendaciones,
        bool FormatoEsperado)
    {
        /// <summary>Todo el texto que se le va a mostrar al usuario: lo que revisa el verificador (§6).</summary>
        public string TextoVisible => string.Join(
            '\n',
            new[] { Resumen }.Concat(Secciones.SelectMany(s => new[] { s.Titulo, s.Texto })).Concat(Recomendaciones));
    }

    /// <summary>Interpreta el texto del modelo.</summary>
    /// <param name="texto">Lo que devolvió el modelo.</param>
    /// <returns>Las partes de la respuesta.</returns>
    public static Interpretacion Interpretar(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var limpio = texto.Trim();
        var inicio = limpio.IndexOf('{');
        var fin = limpio.LastIndexOf('}');
        if (inicio >= 0 && fin > inicio)
        {
            try
            {
                using var json = JsonDocument.Parse(limpio[inicio..(fin + 1)]);
                if (json.RootElement.ValueKind == JsonValueKind.Object
                    && Texto(json.RootElement, "resumen") is { Length: > 0 } resumen)
                {
                    return new Interpretacion(resumen, Secciones(json.RootElement), Textos(json.RootElement, "recomendaciones"), true);
                }
            }
            catch (JsonException)
            {
                // No es un JSON válido: va como texto.
            }
        }

        return new Interpretacion(limpio, [], [], false);
    }

    private static string? Texto(JsonElement objeto, string nombre)
        => Propiedad(objeto, nombre) is { ValueKind: JsonValueKind.String } valor ? valor.GetString()!.Trim() : null;

    private static IReadOnlyList<string> Textos(JsonElement objeto, string nombre)
        => Propiedad(objeto, nombre) is { ValueKind: JsonValueKind.Array } lista
            ? [.. lista.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!.Trim()).Where(t => t.Length > 0)]
            : [];

    private static IReadOnlyList<SeccionDto> Secciones(JsonElement objeto)
        => Propiedad(objeto, "secciones") is { ValueKind: JsonValueKind.Array } lista
            ? [.. lista.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.Object)
                .Select(e => (Titulo: Texto(e, "titulo") ?? string.Empty, Texto: Texto(e, "texto") ?? string.Empty))
                .Where(s => s.Texto.Length > 0)
                .Select(s => new SeccionDto(s.Titulo, s.Texto))]
            : [];

    /// <summary>La propiedad, sin distinguir mayúsculas («Resumen» o «resumen»).</summary>
    private static JsonElement? Propiedad(JsonElement objeto, string nombre)
    {
        foreach (var propiedad in objeto.EnumerateObject())
        {
            if (string.Equals(propiedad.Name, nombre, StringComparison.OrdinalIgnoreCase))
            {
                return propiedad.Value;
            }
        }

        return null;
    }
}
