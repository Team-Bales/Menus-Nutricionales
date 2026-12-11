using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Base HTTP compartida por los clientes de cada recurso del catálogo (issue #529).</summary>
public abstract class ClienteDeCatalogo(HttpClient http)
{
    /// <summary>Opciones JSON web con las que se leen y envían los cuerpos de la API.</summary>
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>GET que devuelve el cuerpo deserializado; lanza <see cref="ApiException"/> si falla o viene vacío.</summary>
    protected async Task<T> ObtenerAsync<T>(string route, CancellationToken ct)
    {
        using var response = await http.GetAsync(route, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    /// <summary>Envía un cuerpo JSON y devuelve la respuesta deserializada.</summary>
    protected async Task<T> EnviarAsync<T>(HttpMethod method, string route, object body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, route) { Content = JsonContent.Create(body, options: Json) };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    /// <summary>Envía una petición que no devuelve contenido; el cuerpo es opcional.</summary>
    protected async Task EnviarSinContenidoAsync(HttpMethod method, string route, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, route);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
    }

    /// <summary>GET de una ficha que devuelve <see langword="null"/> cuando la API responde 404.</summary>
    protected async Task<FichaNutricional?> ObtenerONullAsync(string route, CancellationToken ct)
    {
        using var response = await http.GetAsync(route, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<FichaNutricional>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    /// <summary>Envía una ficha nutricional y devuelve la ficha guardada.</summary>
    protected async Task<FichaNutricional> EnviarFichaAsync(HttpMethod method, string route, FichaNutricional ficha, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, route) { Content = JsonContent.Create(ficha, options: Json) };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<FichaNutricional>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    /// <summary>Cuerpo de la clasificación (grupo, tipo de preparación y nivel calórico) de un alimento o plato.</summary>
    protected static object Clasificacion(ClasificacionFormulario item) => new
    {
        item.GrupoNutricionalId,
        item.TipoPreparacionId,
        item.NivelCaloricoId
    };

    /// <summary>Ruta paginada con los filtros por grupo, tipo y nivel que estén presentes.</summary>
    protected static string RutaPaginada(string route, Guid? grupo, Guid? tipo, Guid? nivel, int page, int size)
    {
        var query = new List<string> { $"page={page}", $"size={size}" };
        if (grupo is not null)
        {
            query.Add($"grupo={grupo}");
        }

        if (tipo is not null)
        {
            query.Add($"tipo={tipo}");
        }

        if (nivel is not null)
        {
            query.Add($"nivel={nivel}");
        }
        return $"{route}?{string.Join("&", query)}";
    }

    /// <summary>Ruta paginada con un único filtro opcional, con el nombre de query indicado.</summary>
    protected static string RutaPaginada(string route, string nombreDeFiltro, Guid? filtro, int page, int size)
    {
        var query = new List<string> { $"page={page}", $"size={size}" };
        if (filtro is not null)
        {
            query.Add($"{nombreDeFiltro}={filtro}");
        }

        return $"{route}?{string.Join("&", query)}";
    }

    /// <summary>Respuesta de la API al crear un recurso.</summary>
    /// <param name="Id">Identificador del recurso creado.</param>
    protected sealed record IdCreado(Guid Id);
}
