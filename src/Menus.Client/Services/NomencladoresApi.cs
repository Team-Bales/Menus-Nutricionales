using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de nomencladores (<c>api/nomencladores</c>).</summary>
public sealed class NomencladoresApi(HttpClient http) : ClienteDeCatalogo(http), INomencladoresApi
{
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

    private async Task<IReadOnlyList<Nomenclador>> ObtenerListaAsync(string route, CancellationToken ct)
        => await ObtenerAsync<List<Nomenclador>>(route, ct);

    private static string RutaNomenclador(TipoDeNomenclador tipo) => tipo switch
    {
        TipoDeNomenclador.GruposNutricionales => "api/nomencladores/grupos-nutricionales",
        TipoDeNomenclador.RestriccionesAlimentarias => "api/nomencladores/restricciones-alimentarias",
        TipoDeNomenclador.ProgramasAtencion => "api/nomencladores/programas-atencion",
        TipoDeNomenclador.Especialidades => "api/nomencladores/especialidades",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "El nomenclador no es administrable."),
    };
}
