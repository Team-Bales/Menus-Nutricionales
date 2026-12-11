using Menus.Application.Comun;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.GestionDeMenus;

/// <summary>
/// Un nutricionista solo accede a los datos de las dietas en las que está autorizado (RF-07, #410): «atender la misma
/// dieta» es estar autorizado en ella, cualquiera sea el nutricionista que creó el menú, registró la valoración o
/// vinculó el reemplazo. Se aplica a menús, valoraciones e IA.
/// </summary>
/// <remarks>
/// <para>
/// La aplican el listado y el detalle de menús (#410), el registro y el listado de valoraciones, el registro de
/// reemplazos y las consultas de IA, después de comprobar que el recurso existe: un id que no existe da 404 antes
/// que 403, como en el resto de la API.
/// </para>
/// <para>
/// Solo restringe al nutricionista. El paciente ya recibe 403 por la política de la ruta, y el Admin no tiene dietas
/// autorizadas: donde su política lo deja pasar, ve los de cualquier dieta.
/// </para>
/// </remarks>
internal static class AutorizacionPorDieta
{
    /// <summary>Mensaje del 403.</summary>
    internal const string Mensaje = "Solo puedes acceder a las dietas en las que estás autorizado.";

    /// <summary>Comprueba que quien consulta pueda ver los menús de la dieta.</summary>
    /// <param name="identidad">Identidad del token.</param>
    /// <param name="nutricionistas">Repositorio de nutricionistas, para sus dietas autorizadas.</param>
    /// <param name="dietaId">Dieta de los menús.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="AccesoDenegadoException">
    /// Si es un nutricionista sin ficha en el token, que no existe o que no está autorizado en la dieta.
    /// </exception>
    public static async Task ComprobarAsync(
        IIdentidadAutenticada identidad,
        INutricionistaRepository nutricionistas,
        Guid dietaId,
        CancellationToken ct)
    {
        if (identidad.Rol != RolesUsuario.Nutricionista)
        {
            return;
        }

        var nutricionista = identidad.EntidadId is { } id ? await nutricionistas.GetByIdAsync(id, ct) : null;
        if (nutricionista is null || nutricionista.DietasAutorizadas.All(a => a.DietaId != dietaId))
        {
            throw new AccesoDenegadoException(Mensaje);
        }
    }

    /// <summary>
    /// Las dietas en las que está autorizado el nutricionista de la sesión, para filtrar lo que devuelve.
    /// </summary>
    /// <param name="identidad">Identidad del token.</param>
    /// <param name="nutricionistas">Repositorio de nutricionistas, para sus dietas autorizadas.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>
    /// Los identificadores de las dietas autorizadas cuando el rol es <see cref="RolesUsuario.Nutricionista"/>; null
    /// para cualquier otro rol (el Admin no filtra, y el paciente ya recibe solo lo suyo por la política de la ruta).
    /// Devuelve vacía si el nutricionista no tiene ficha o no está autorizado en ninguna dieta.
    /// </returns>
    public static async Task<IReadOnlySet<Guid>?> DietasAutorizadasAsync(
        IIdentidadAutenticada identidad,
        INutricionistaRepository nutricionistas,
        CancellationToken ct)
    {
        if (identidad.Rol != RolesUsuario.Nutricionista)
        {
            return null;
        }

        var nutricionista = identidad.EntidadId is { } id ? await nutricionistas.GetByIdAsync(id, ct) : null;
        if (nutricionista is null)
        {
            return new HashSet<Guid>().AsReadOnly();
        }

        return nutricionista.DietasAutorizadas.Select(a => a.DietaId).ToHashSet().AsReadOnly();
    }

    /// <summary>
    /// Filtra <paramref name="elementos"/> a los de las dietas que atiende el nutricionista de la sesión (RF-07).
    /// </summary>
    /// <param name="elementos">Elementos con dieta propia (menús, servicios, valoraciones por menú).</param>
    /// <param name="dietaDe">Obtiene el identificador de la dieta de cada elemento.</param>
    /// <param name="identidad">Identidad del token.</param>
    /// <param name="nutricionistas">Repositorio de nutricionistas, para sus dietas autorizadas.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>
    /// Los mismos elementos sin filtrar cuando quien consulta no es nutricionista (null = no filtra: el Admin ve todo
    /// y el paciente ya recibe solo lo suyo por la política de la ruta); vacía, nunca 403, cuando el nutricionista no
    /// atiende ninguna dieta.
    /// </returns>
    public static async Task<IReadOnlyList<T>> FiltrarPorDietasAutorizadasAsync<T>(
        IReadOnlyList<T> elementos,
        Func<T, Guid> dietaDe,
        IIdentidadAutenticada identidad,
        INutricionistaRepository nutricionistas,
        CancellationToken ct)
    {
        var autorizadas = await DietasAutorizadasAsync(identidad, nutricionistas, ct);
        if (autorizadas is null)
        {
            return elementos;
        }

        return [.. elementos.Where(e => autorizadas.Contains(dietaDe(e)))];
    }
}
