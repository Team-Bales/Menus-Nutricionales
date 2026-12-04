namespace Menus.Client.Services;

/// <summary>Mensajes que se muestran cuando la API no llega a responder o MongoDB no está disponible.</summary>
public static class MensajesDeConexion
{
    /// <summary>La petición no obtuvo respuesta: API caída, sin red, CORS o tiempo agotado.</summary>
    public const string SinServidor = "No se pudo conectar con el servidor. Comprueba tu conexión e inténtalo de nuevo.";

    /// <summary>
    /// Detalle contractual del 503 cuando la API se ejecuta sin MongoDB configurado.
    /// Solo ese mensaje oculta por completo la sección de ficha nutricional.
    /// </summary>
    public const string MongoNoConfigurado = "La ficha nutricional no está disponible: MongoDB no está configurado.";

    /// <summary>
    /// Detalle contractual del 503 cuando MongoDB está caído. Se muestra como un error más, no oculta la sección.
    /// </summary>
    public const string MongoNoResponde = "MongoDB no responde.";
}
