using Menus.Client.Prensa;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints de la prensa interna (#513).</summary>
public interface IComunicadosApi
{
    /// <summary>Los vigentes dirigidos al rol de la sesión (<c>GET api/comunicados</c>).</summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La API respondió con un error.</exception>
    /// <param name="recientes">Cuántos de los más recientes devolver; si es nulo, todos.</param>
    Task<IReadOnlyList<Comunicado>> VigentesAsync(int? recientes = null, CancellationToken ct = default);

    /// <summary>Todos, retirados incluidos; solo el Admin (<c>GET api/comunicados/todos</c>).</summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La API respondió con un error.</exception>
    Task<IReadOnlyList<Comunicado>> TodosAsync(CancellationToken ct = default);

    /// <summary>Publica un comunicado.</summary>
    /// <param name="formulario">Datos del comunicado.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La API respondió con un error.</exception>
    Task PublicarAsync(ComunicadoFormulario formulario, CancellationToken ct = default);

    /// <summary>Cambia un comunicado vigente.</summary>
    /// <param name="id">Comunicado.</param>
    /// <param name="formulario">Datos nuevos.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La API respondió con un error.</exception>
    Task EditarAsync(Guid id, ComunicadoFormulario formulario, CancellationToken ct = default);

    /// <summary>Deja de mostrar un comunicado.</summary>
    /// <param name="id">Comunicado.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">La API respondió con un error.</exception>
    Task RetirarAsync(Guid id, CancellationToken ct = default);
}
