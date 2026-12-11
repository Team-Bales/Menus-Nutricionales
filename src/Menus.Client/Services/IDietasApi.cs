using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints de dietas, su cobertura de grupos y restricciones, y su disponibilidad calórica.</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface IDietasApi
{
    /// <summary>Una página de dietas, opcionalmente de un programa de atención (<c>GET api/dietas</c>).</summary>
    Task<Pagina<Dieta>> ListarDietasAsync(Guid? programa, int page, int size, CancellationToken ct = default);

    /// <summary>Todas las dietas, pidiendo las páginas de a 100 hasta completar el total.</summary>
    Task<IReadOnlyList<Dieta>> ListarTodasLasDietasAsync(CancellationToken ct = default);

    /// <summary>Una dieta con sus grupos cubiertos y sus restricciones (<c>GET api/dietas/{id}</c>).</summary>
    Task<DietaDetalle> ObtenerDietaAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Disponibilidad calórica de la dieta, la consulta R1 (<c>GET api/dietas/{id}/disponibilidad-calorica</c>, #395).
    /// </summary>
    /// <exception cref="ApiException">404 si la dieta no existe.</exception>
    Task<DisponibilidadCalorica> ObtenerDisponibilidadCaloricaAsync(Guid dietaId, CancellationToken ct = default);

    /// <summary>Agrega a la dieta un grupo nutricional, requerido o restringido (<c>POST api/dietas/{id}/grupos</c>).</summary>
    Task AgregarGrupoDietaAsync(Guid dietaId, GrupoCubiertoFormulario grupo, CancellationToken ct = default);

    /// <summary>Quita un grupo nutricional de la dieta (<c>DELETE api/dietas/{id}/grupos/{grupoId}</c>).</summary>
    Task QuitarGrupoDietaAsync(Guid dietaId, Guid grupoId, CancellationToken ct = default);

    /// <summary>Agrega una restricción alimentaria a la dieta (<c>POST api/dietas/{id}/restricciones</c>).</summary>
    Task AgregarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default);

    /// <summary>Quita una restricción alimentaria de la dieta (<c>DELETE api/dietas/{id}/restricciones/{restriccionId}</c>).</summary>
    Task QuitarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default);

    /// <summary>Crea una dieta con su cobertura y sus restricciones (<c>POST api/dietas</c>, solo Admin, #425).</summary>
    /// <returns>El identificador de la dieta creada.</returns>
    /// <exception cref="ApiException">422 si los datos no son válidos; 409 si el nombre ya existe.</exception>
    Task<Guid> CrearDietaAsync(DietaFormulario dieta, CancellationToken ct = default);

    /// <summary>Cambia el nombre y el programa de una dieta (<c>PUT api/dietas/{id}</c>, solo Admin, #425).</summary>
    Task ActualizarDietaAsync(Guid id, DatosDeDietaFormulario dieta, CancellationToken ct = default);

    /// <summary>Da de baja una dieta (<c>DELETE api/dietas/{id}</c>, solo Admin, #425).</summary>
    /// <exception cref="ApiException">409 si la dieta está en uso (menús, pacientes o nutricionistas).</exception>
    Task EliminarDietaAsync(Guid id, CancellationToken ct = default);
}
