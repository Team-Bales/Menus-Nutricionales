using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints de nomencladores (grupos, restricciones, programas, especialidades, tipos de preparación y niveles calóricos).</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface INomencladoresApi
{
    /// <summary>Grupos nutricionales (<c>GET api/nomencladores/grupos-nutricionales</c>).</summary>
    Task<IReadOnlyList<Nomenclador>> ListarGruposAsync(CancellationToken ct = default);

    /// <summary>Restricciones alimentarias (<c>GET api/nomencladores/restricciones-alimentarias</c>).</summary>
    Task<IReadOnlyList<Nomenclador>> ListarRestriccionesAsync(CancellationToken ct = default);

    /// <summary>Programas de atención (<c>GET api/nomencladores/programas-atencion</c>).</summary>
    Task<IReadOnlyList<Nomenclador>> ListarProgramasAsync(CancellationToken ct = default);

    /// <summary>Especialidades (<c>GET api/nomencladores/especialidades</c>).</summary>
    Task<IReadOnlyList<Nomenclador>> ListarEspecialidadesAsync(CancellationToken ct = default);

    /// <summary>Tipos de preparación, catálogo cerrado (<c>GET api/nomencladores/tipos-preparacion</c>).</summary>
    Task<IReadOnlyList<Nomenclador>> ListarTiposPreparacionAsync(CancellationToken ct = default);

    /// <summary>Niveles calóricos, catálogo cerrado (<c>GET api/nomencladores/niveles-caloricos</c>).</summary>
    Task<IReadOnlyList<Nomenclador>> ListarNivelesCaloricosAsync(CancellationToken ct = default);

    /// <summary>Agrega un elemento a un nomenclador abierto y devuelve su id (<c>POST</c>).</summary>
    Task<Guid> CrearNomencladorAsync(TipoDeNomenclador tipo, NomencladorFormulario formulario, CancellationToken ct = default);

    /// <summary>Elimina un elemento de un nomenclador abierto (<c>DELETE</c>).</summary>
    Task EliminarNomencladorAsync(TipoDeNomenclador tipo, Guid id, CancellationToken ct = default);
}
