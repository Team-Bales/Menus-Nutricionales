using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints de restricciones alimentarias y los grupos que excluyen.</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface IRestriccionesApi
{
    /// <summary>Una restricción alimentaria con los grupos que excluye (<c>GET api/nomencladores/restricciones-alimentarias/{id}</c>).</summary>
    Task<RestriccionAlimentariaDetalle> ObtenerRestriccionAsync(Guid id, CancellationToken ct = default);

    /// <summary>Registra que la restricción excluye un grupo (<c>POST …/{id}/grupos-excluidos</c>, solo Admin, #425).</summary>
    /// <exception cref="ApiException">409 si alguna dieta con esa restricción exige cubrir el grupo (RS-11).</exception>
    Task ExcluirGrupoAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default);

    /// <summary>Quita la exclusión de un grupo en la restricción (<c>DELETE …/{id}/grupos-excluidos/{grupoId}</c>, solo Admin, #425).</summary>
    Task QuitarExclusionAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default);
}
