using System.Text.Json;

namespace Menus.Client.Services;

/// <summary>Traducción común de las respuestas de error de la API a <see cref="ApiException"/>.</summary>
internal static class RespuestasDeApi
{
    /// <summary>
    /// No hace nada si la respuesta es exitosa; si no, lanza <see cref="ApiException"/> con el
    /// <c>detail</c> del <c>ProblemDetails</c> o, si no lo hay, con un mensaje genérico, y con los mensajes por campo
    /// de su clave <c>errores</c> cuando la trae (un 422 de validación).
    /// </summary>
    /// <param name="response">Respuesta recibida de la API.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La respuesta no tiene un código de éxito.</exception>
    public static async Task LanzarSiErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var mensaje = $"La API respondió {(int)response.StatusCode}.";
        Dictionary<string, string[]>? errores = null;
        var contenido = await response.Content.ReadAsStringAsync(ct);
        if (!string.IsNullOrWhiteSpace(contenido))
        {
            try
            {
                using var documento = JsonDocument.Parse(contenido);
                var raiz = documento.RootElement;
                if (raiz.ValueKind == JsonValueKind.Object)
                {
                    if (raiz.TryGetProperty("detail", out var detalle)
                        && detalle.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(detalle.GetString()))
                    {
                        mensaje = detalle.GetString()!;
                    }

                    if (raiz.TryGetProperty("errores", out var porCampo))
                    {
                        errores = LeerErrores(porCampo);
                    }
                }
            }
            catch (JsonException)
            {
                // La respuesta no usa ProblemDetails; se conserva un mensaje genérico y seguro.
            }
        }

        throw new ApiException(response.StatusCode, mensaje, null, errores);
    }

    /// <summary>
    /// Lee <c>{ "Campo": ["mensaje", …] }</c>. Ignora lo que no tenga esa forma: un campo que no es una lista o
    /// mensajes que no son texto.
    /// </summary>
    private static Dictionary<string, string[]>? LeerErrores(JsonElement porCampo)
    {
        if (porCampo.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var errores = new Dictionary<string, string[]>();
        foreach (var campo in porCampo.EnumerateObject())
        {
            if (campo.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var mensajes = campo.Value.EnumerateArray()
                .Where(m => m.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(m.GetString()))
                .Select(m => m.GetString()!)
                .ToArray();
            if (mensajes.Length > 0)
            {
                errores[campo.Name] = mensajes;
            }
        }

        return errores;
    }
}
