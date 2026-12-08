using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints de platos y su composición.</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface IPlatosApi
{
    /// <summary>Una página de platos, filtrable por grupo, tipo de preparación y nivel calórico (<c>GET api/platos</c>).</summary>
    Task<Pagina<Plato>> ListarPlatosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default);

    /// <summary>Un plato con su composición (<c>GET api/platos/{id}</c>).</summary>
    Task<PlatoDetalle> ObtenerPlatoAsync(Guid id, CancellationToken ct = default);

    /// <summary>Registra un plato con sus ingredientes iniciales y devuelve su id (<c>POST api/platos</c>).</summary>
    Task<Guid> CrearPlatoAsync(ClasificacionFormulario plato, IReadOnlyList<IngredienteFormulario> ingredientes, CancellationToken ct = default);

    /// <summary>Reclasifica un plato; el nombre no se envía, porque no cambia (<c>PUT api/platos/{id}</c>).</summary>
    Task ActualizarPlatoAsync(Guid id, ClasificacionFormulario plato, CancellationToken ct = default);

    /// <summary>Elimina un plato (<c>DELETE api/platos/{id}</c>).</summary>
    Task EliminarPlatoAsync(Guid id, CancellationToken ct = default);

    /// <summary>Agrega un alimento a la composición del plato (<c>POST api/platos/{id}/ingredientes</c>).</summary>
    Task AgregarIngredienteAsync(Guid platoId, IngredienteFormulario ingrediente, CancellationToken ct = default);

    /// <summary>Quita un alimento de la composición del plato (<c>DELETE api/platos/{id}/ingredientes/{alimentoId}</c>).</summary>
    Task QuitarIngredienteAsync(Guid platoId, Guid alimentoId, CancellationToken ct = default);
}
