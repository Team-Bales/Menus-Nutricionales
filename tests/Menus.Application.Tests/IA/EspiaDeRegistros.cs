using Microsoft.Extensions.Logging;

namespace Menus.Application.Tests.IA;

/// <summary>Logger que guarda el nivel, el mensaje formateado y la excepción de cada registro.</summary>
internal sealed class EspiaDeRegistros<T> : ILogger<T>
{
    public List<(LogLevel Nivel, string Mensaje, Exception? Excepcion)> Registros { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Registros.Add((logLevel, formatter(state, exception), exception));
}
