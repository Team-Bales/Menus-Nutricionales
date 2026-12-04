using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de alimentos, platos y nomencladores.</summary>
public sealed class CatalogoApi(HttpClient http) : ICatalogoApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public Task<IReadOnlyList<Nomenclador>> ListarGruposAsync(CancellationToken ct = default)
        => ObtenerListaAsync("api/nomencladores/grupos-nutricionales", ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<Nomenclador>> ListarRestriccionesAsync(CancellationToken ct = default)
        => ObtenerListaAsync("api/nomencladores/restricciones-alimentarias", ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<Nomenclador>> ListarProgramasAsync(CancellationToken ct = default)
        => ObtenerListaAsync("api/nomencladores/programas-atencion", ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<Nomenclador>> ListarEspecialidadesAsync(CancellationToken ct = default)
        => ObtenerListaAsync("api/nomencladores/especialidades", ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<Nomenclador>> ListarTiposPreparacionAsync(CancellationToken ct = default)
        => ObtenerListaAsync("api/nomencladores/tipos-preparacion", ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<Nomenclador>> ListarNivelesCaloricosAsync(CancellationToken ct = default)
        => ObtenerListaAsync("api/nomencladores/niveles-caloricos", ct);

    /// <inheritdoc />
    public async Task<Guid> CrearNomencladorAsync(TipoDeNomenclador tipo, NomencladorFormulario formulario, CancellationToken ct = default)
        => (await EnviarAsync<IdCreado>(HttpMethod.Post, RutaNomenclador(tipo), formulario, ct)).Id;

    /// <inheritdoc />
    public Task EliminarNomencladorAsync(TipoDeNomenclador tipo, Guid id, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"{RutaNomenclador(tipo)}/{id}", null, ct);

    /// <inheritdoc />
    public Task<Pagina<Dieta>> ListarDietasAsync(Guid? programa, int page, int size, CancellationToken ct = default)
        => ObtenerAsync<Pagina<Dieta>>(RutaPaginada("api/dietas", "programa", programa, page, size), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Dieta>> ListarTodasLasDietasAsync(CancellationToken ct = default)
    {
        const int size = 100;
        var firstPage = await ListarDietasAsync(null, 1, size, ct);
        var dietas = firstPage.Data.ToList();
        var pages = (int)Math.Ceiling(firstPage.Total / (double)size);

        for (var page = 2; page <= pages; page++)
        {
            dietas.AddRange((await ListarDietasAsync(null, page, size, ct)).Data);
        }

        return dietas;
    }

    /// <inheritdoc />
    public Task<DietaDetalle> ObtenerDietaAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<DietaDetalle>($"api/dietas/{id}", ct);

    /// <inheritdoc />
    public Task<DisponibilidadCalorica> ObtenerDisponibilidadCaloricaAsync(Guid dietaId, CancellationToken ct = default)
        => ObtenerAsync<DisponibilidadCalorica>($"api/dietas/{dietaId}/disponibilidad-calorica", ct);

    /// <inheritdoc />
    public Task AgregarGrupoDietaAsync(Guid dietaId, GrupoCubiertoFormulario grupo, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Post, $"api/dietas/{dietaId}/grupos", grupo, ct);

    /// <inheritdoc />
    public Task QuitarGrupoDietaAsync(Guid dietaId, Guid grupoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/dietas/{dietaId}/grupos/{grupoId}", null, ct);

    /// <inheritdoc />
    public Task AgregarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Post, $"api/dietas/{dietaId}/restricciones", new { RestriccionAlimentariaId = restriccionId }, ct);

    /// <inheritdoc />
    public Task QuitarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/dietas/{dietaId}/restricciones/{restriccionId}", null, ct);

    /// <inheritdoc />
    public async Task<Guid> CrearDietaAsync(DietaFormulario dieta, CancellationToken ct = default)
    {
        var cuerpo = new
        {
            dieta.Nombre,
            dieta.ProgramaAtencionId,
            Grupos = dieta.Grupos.Select(g => new { g.GrupoNutricionalId, g.Tipo }),
            dieta.Restricciones,
        };
        return (await EnviarAsync<IdCreado>(HttpMethod.Post, "api/dietas", cuerpo, ct)).Id;
    }

    /// <inheritdoc />
    public Task ActualizarDietaAsync(Guid id, DatosDeDietaFormulario dieta, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Put, $"api/dietas/{id}", new { dieta.Nombre, dieta.ProgramaAtencionId }, ct);

    /// <inheritdoc />
    public Task EliminarDietaAsync(Guid id, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/dietas/{id}", null, ct);

    /// <inheritdoc />
    public Task<RestriccionAlimentariaDetalle> ObtenerRestriccionAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<RestriccionAlimentariaDetalle>($"api/nomencladores/restricciones-alimentarias/{id}", ct);

    /// <inheritdoc />
    public Task ExcluirGrupoAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(
            HttpMethod.Post,
            $"api/nomencladores/restricciones-alimentarias/{restriccionId}/grupos-excluidos",
            new { GrupoNutricionalId = grupoId },
            ct);

    /// <inheritdoc />
    public Task QuitarExclusionAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(
            HttpMethod.Delete, $"api/nomencladores/restricciones-alimentarias/{restriccionId}/grupos-excluidos/{grupoId}", null, ct);

    /// <inheritdoc />
    public Task<Pagina<Alimento>> ListarAlimentosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default)
        => ObtenerAsync<Pagina<Alimento>>(RutaPaginada("api/alimentos", grupo, tipo, nivel, page, size), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Alimento>> ListarTodosLosAlimentosAsync(CancellationToken ct = default)
    {
        const int size = 100;
        var firstPage = await ListarAlimentosAsync(null, null, null, 1, size, ct);
        var alimentos = firstPage.Data.ToList();
        var pages = (int)Math.Ceiling(firstPage.Total / (double)size);

        for (var page = 2; page <= pages; page++)
        {
            alimentos.AddRange((await ListarAlimentosAsync(null, null, null, page, size, ct)).Data);
        }

        return alimentos;
    }

    /// <inheritdoc />
    public Task<Alimento> ObtenerAlimentoAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<Alimento>($"api/alimentos/{id}", ct);

    /// <inheritdoc />
    public async Task<Guid> CrearAlimentoAsync(ClasificacionFormulario alimento, CancellationToken ct = default)
        => (await EnviarAsync<IdCreado>(HttpMethod.Post, "api/alimentos", alimento, ct)).Id;

    /// <inheritdoc />
    public Task ActualizarAlimentoAsync(Guid id, ClasificacionFormulario alimento, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Put, $"api/alimentos/{id}", Clasificacion(alimento), ct);

    /// <inheritdoc />
    public Task EliminarAlimentoAsync(Guid id, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/alimentos/{id}", null, ct);

    /// <inheritdoc />
    public Task<Pagina<Plato>> ListarPlatosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default)
        => ObtenerAsync<Pagina<Plato>>(RutaPaginada("api/platos", grupo, tipo, nivel, page, size), ct);

    /// <inheritdoc />
    public Task<PlatoDetalle> ObtenerPlatoAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<PlatoDetalle>($"api/platos/{id}", ct);

    /// <inheritdoc />
    public async Task<Guid> CrearPlatoAsync(ClasificacionFormulario plato, IReadOnlyList<IngredienteFormulario> ingredientes, CancellationToken ct = default)
    {
        var request = new
        {
            plato.Nombre,
            plato.GrupoNutricionalId,
            plato.TipoPreparacionId,
            plato.NivelCaloricoId,
            Ingredientes = ingredientes.Select(i => new { i.AlimentoId, i.Cantidad })
        };

        return (await EnviarAsync<IdCreado>(HttpMethod.Post, "api/platos", request, ct)).Id;
    }

    /// <inheritdoc />
    public Task ActualizarPlatoAsync(Guid id, ClasificacionFormulario plato, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Put, $"api/platos/{id}", Clasificacion(plato), ct);

    /// <inheritdoc />
    public Task EliminarPlatoAsync(Guid id, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/platos/{id}", null, ct);

    /// <inheritdoc />
    public Task AgregarIngredienteAsync(Guid platoId, IngredienteFormulario ingrediente, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Post, $"api/platos/{platoId}/ingredientes", ingrediente, ct);

    /// <inheritdoc />
    public Task QuitarIngredienteAsync(Guid platoId, Guid alimentoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/platos/{platoId}/ingredientes/{alimentoId}", null, ct);

    /// <inheritdoc />
    public async Task<FichaNutricional?> ObtenerFichaAlimentoAsync(Guid id, CancellationToken ct = default)
        => await ObtenerONullAsync($"api/alimentos/{id}/ficha", ct);

    /// <inheritdoc />
    public async Task<FichaNutricional?> ObtenerFichaPlatoAsync(Guid id, CancellationToken ct = default)
        => await ObtenerONullAsync($"api/platos/{id}/ficha", ct);

    /// <inheritdoc />
    public async Task<FichaNutricional> GuardarFichaAlimentoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default)
        => await EnviarFichaAsync(HttpMethod.Put, $"api/alimentos/{id}/ficha", ficha, ct);

    /// <inheritdoc />
    public async Task<FichaNutricional> GuardarFichaPlatoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default)
        => await EnviarFichaAsync(HttpMethod.Put, $"api/platos/{id}/ficha", ficha, ct);

    private async Task<IReadOnlyList<Nomenclador>> ObtenerListaAsync(string route, CancellationToken ct)
        => await ObtenerAsync<List<Nomenclador>>(route, ct);

    private async Task<T> ObtenerAsync<T>(string route, CancellationToken ct)
    {
        using var response = await http.GetAsync(route, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    private async Task<T> EnviarAsync<T>(HttpMethod method, string route, object body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, route) { Content = JsonContent.Create(body, options: Json) };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    private async Task EnviarSinContenidoAsync(HttpMethod method, string route, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, route);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
    }

    private async Task<FichaNutricional?> ObtenerONullAsync(string route, CancellationToken ct)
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

    private async Task<FichaNutricional> EnviarFichaAsync(HttpMethod method, string route, FichaNutricional ficha, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, route) { Content = JsonContent.Create(ficha, options: Json) };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<FichaNutricional>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    private static object Clasificacion(ClasificacionFormulario item) => new
    {
        item.GrupoNutricionalId,
        item.TipoPreparacionId,
        item.NivelCaloricoId
    };

    private static string RutaNomenclador(TipoDeNomenclador tipo) => tipo switch
    {
        TipoDeNomenclador.GruposNutricionales => "api/nomencladores/grupos-nutricionales",
        TipoDeNomenclador.RestriccionesAlimentarias => "api/nomencladores/restricciones-alimentarias",
        TipoDeNomenclador.ProgramasAtencion => "api/nomencladores/programas-atencion",
        TipoDeNomenclador.Especialidades => "api/nomencladores/especialidades",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "El nomenclador no es administrable."),
    };

    private static string RutaPaginada(string route, Guid? grupo, Guid? tipo, Guid? nivel, int page, int size)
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

    private static string RutaPaginada(string route, string nombreDeFiltro, Guid? filtro, int page, int size)
    {
        var query = new List<string> { $"page={page}", $"size={size}" };
        if (filtro is not null)
        {
            query.Add($"{nombreDeFiltro}={filtro}");
        }

        return $"{route}?{string.Join("&", query)}";
    }

    private sealed record IdCreado(Guid Id);
}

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
