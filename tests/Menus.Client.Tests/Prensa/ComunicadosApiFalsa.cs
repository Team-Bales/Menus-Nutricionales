using Menus.Client.Prensa;
using Menus.Client.Services;

namespace Menus.Client.Tests.Prensa;

/// <summary>Falso de <see cref="IComunicadosApi"/> para las pruebas de la prensa interna (#513).</summary>
internal sealed class ComunicadosApiFalsa : IComunicadosApi
{
    /// <summary>Lo que devuelven las dos listas.</summary>
    public List<Comunicado> Comunicados { get; set; } = [];

    /// <summary>Si se indica, se lanza en las llamadas siguientes.</summary>
    public ApiException? Error { get; set; }

    /// <summary>Si se indica, solo fallan las lecturas siguientes.</summary>
    public ApiException? ErrorAlListar { get; set; }

    /// <summary>Si se indica, las escrituras esperan a que se complete.</summary>
    public TaskCompletionSource? Pausa { get; set; }

    /// <summary>Si se indica, las lecturas esperan a que se complete.</summary>
    public TaskCompletionSource? PausaAlListar { get; set; }

    /// <summary>Llamadas recibidas, en orden.</summary>
    public List<string> Llamadas { get; } = [];

    /// <summary>El último formulario enviado.</summary>
    public ComunicadoFormulario? Enviado { get; private set; }

    public async Task<IReadOnlyList<Comunicado>> VigentesAsync(int? recientes = null, CancellationToken ct = default)
    {
        var lista = await ListarAsync("vigentes");
        if (recientes is { } n && n > 0)
        {
            lista = [.. lista.OrderByDescending(c => c.FechaPublicacion).Take(n)];
        }

        return lista;
    }

    public Task<IReadOnlyList<Comunicado>> TodosAsync(CancellationToken ct = default) => ListarAsync("todos");

    public Task PublicarAsync(ComunicadoFormulario formulario, CancellationToken ct = default)
        => EscribirAsync("publicar", formulario);

    public Task EditarAsync(Guid id, ComunicadoFormulario formulario, CancellationToken ct = default)
        => EscribirAsync($"editar:{id}", formulario);

    public Task RetirarAsync(Guid id, CancellationToken ct = default) => EscribirAsync($"retirar:{id}", null);

    private async Task<IReadOnlyList<Comunicado>> ListarAsync(string llamada)
    {
        Llamadas.Add(llamada);
        if (PausaAlListar is not null)
        {
            await PausaAlListar.Task;
        }

        await Task.Yield();
        return (ErrorAlListar ?? Error) is { } error ? throw error : Comunicados;
    }

    private async Task EscribirAsync(string llamada, ComunicadoFormulario? formulario)
    {
        Llamadas.Add(llamada);
        Enviado = formulario;
        if (Pausa is not null)
        {
            await Pausa.Task;
        }

        await Task.Yield();
        if (Error is not null)
        {
            throw Error;
        }
    }

    /// <summary>Un comunicado de ejemplo.</summary>
    public static Comunicado Nuevo(
        string titulo, string destinatario = "Todos", bool retirado = false, string? publicadoPor = null)
        => new(
            Guid.NewGuid(), titulo, "Texto de " + titulo, destinatario, new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc),
            retirado ? new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc) : null, publicadoPor);
}
