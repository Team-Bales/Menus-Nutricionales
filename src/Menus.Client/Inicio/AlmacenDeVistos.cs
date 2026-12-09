using System.Text.Json;
using Microsoft.JSInterop;

namespace Menus.Client.Inicio;

/// <summary>Dónde se recuerda qué pendientes ya se vieron; solo en este navegador (#512).</summary>
public interface IAlmacenDeVistos
{
    /// <summary>Las claves de los pendientes que ya vio un usuario.</summary>
    /// <param name="usuario">Identificador del usuario de la sesión.</param>
    Task<IReadOnlySet<string>> LeerAsync(string usuario);

    /// <summary>Guarda las claves de los pendientes que ya vio un usuario, en lugar de las anteriores.</summary>
    /// <param name="usuario">Identificador del usuario de la sesión.</param>
    /// <param name="vistos">Claves de los pendientes vistos.</param>
    Task GuardarAsync(string usuario, IReadOnlyCollection<string> vistos);
}

/// <summary>Guarda los pendientes vistos en <c>localStorage</c> del navegador.</summary>
/// <remarks>
/// No va al servidor a propósito: «visto» es una comodidad de quien mira la pantalla, no un dato del sistema, y así la
/// cola se calcula de lo que ya existe sin tablas nuevas. A cambio, otro navegador o dispositivo los verá como nuevos.
/// Cada usuario tiene su propia entrada, porque en un equipo compartido lo visto por uno no vale para otro.
/// </remarks>
public sealed class AlmacenDeVistos(IJSRuntime javascript) : IAlmacenDeVistos
{
    private static string Clave(string usuario) => $"pendientes-vistos:{usuario}";

    /// <inheritdoc/>
    public async Task<IReadOnlySet<string>> LeerAsync(string usuario)
    {
        var guardado = await javascript.InvokeAsync<string?>("localStorage.getItem", Clave(usuario));
        if (string.IsNullOrWhiteSpace(guardado))
        {
            return new HashSet<string>();
        }

        try
        {
            return JsonSerializer.Deserialize<HashSet<string>>(guardado) ?? [];
        }
        catch (JsonException)
        {
            // Datos ilegibles (alguien los tocó): se parte de cero en vez de romper el inicio.
            return new HashSet<string>();
        }
    }

    /// <inheritdoc/>
    public async Task GuardarAsync(string usuario, IReadOnlyCollection<string> vistos)
        => await javascript.InvokeVoidAsync("localStorage.setItem", Clave(usuario), JsonSerializer.Serialize(vistos));
}
