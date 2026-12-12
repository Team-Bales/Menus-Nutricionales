using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints de alimentos.</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface IAlimentosApi
{
    /// <summary>Una página de alimentos, filtrable por grupo, tipo de preparación y nivel calórico (<c>GET api/alimentos</c>).</summary>
    Task<Pagina<Alimento>> ListarAlimentosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default);

    /// <summary>Todos los alimentos, pidiendo las páginas de a 100 hasta completar el total.</summary>
    Task<IReadOnlyList<Alimento>> ListarTodosLosAlimentosAsync(CancellationToken ct = default);

    /// <summary>Un alimento (<c>GET api/alimentos/{id}</c>).</summary>
    Task<Alimento> ObtenerAlimentoAsync(Guid id, CancellationToken ct = default);

    /// <summary>Registra un alimento y devuelve su id (<c>POST api/alimentos</c>).</summary>
    Task<Guid> CrearAlimentoAsync(ClasificacionFormulario alimento, CancellationToken ct = default);

    /// <summary>Reclasifica un alimento; el nombre no se envía, porque no cambia (<c>PUT api/alimentos/{id}</c>).</summary>
    Task ActualizarAlimentoAsync(Guid id, ClasificacionFormulario alimento, CancellationToken ct = default);

    /// <summary>Elimina un alimento (<c>DELETE api/alimentos/{id}</c>).</summary>
    Task EliminarAlimentoAsync(Guid id, CancellationToken ct = default);
}
