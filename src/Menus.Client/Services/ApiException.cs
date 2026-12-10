using System.Net;

namespace Menus.Client.Services;

/// <summary>Error de una respuesta HTTP que puede mostrarse de forma legible en la UI.</summary>
public sealed class ApiException : Exception
{
    /// <summary>Crea el error con su código y el mensaje para la UI.</summary>
    /// <param name="statusCode">Código HTTP de la respuesta.</param>
    /// <param name="message">Mensaje legible para mostrar.</param>
    public ApiException(HttpStatusCode statusCode, string message)
        : this(statusCode, message, null)
    {
    }

    /// <summary>Crea el error conservando la excepción que lo causó (p. ej., un fallo de conexión).</summary>
    /// <param name="statusCode">Código HTTP de la respuesta, o el que representa el fallo.</param>
    /// <param name="message">Mensaje legible para mostrar.</param>
    /// <param name="innerException">Causa original, o nula.</param>
    public ApiException(HttpStatusCode statusCode, string message, Exception? innerException)
        : this(statusCode, message, innerException, null)
    {
    }

    /// <summary>Crea el error con los mensajes de validación por campo de un 422 (#389).</summary>
    /// <param name="statusCode">Código HTTP de la respuesta.</param>
    /// <param name="message">Mensaje legible para mostrar.</param>
    /// <param name="innerException">Causa original, o nula.</param>
    /// <param name="errores">Mensajes por nombre de campo de la API (p. ej., <c>Email</c>), o nulo si no hay.</param>
    public ApiException(
        HttpStatusCode statusCode,
        string message,
        Exception? innerException,
        IReadOnlyDictionary<string, string[]>? errores)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        Errores = errores ?? new Dictionary<string, string[]>();
    }

    /// <summary>Código HTTP de la respuesta con error.</summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>
    /// Mensajes de validación por nombre de campo de la API (clave <c>errores</c> del <c>ProblemDetails</c> de un 422).
    /// Vacío si la respuesta no los trae.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Errores { get; }
}
