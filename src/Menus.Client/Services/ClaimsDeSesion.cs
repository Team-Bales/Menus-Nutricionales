namespace Menus.Client.Services;

/// <summary>Claims propios del JWT que la UI necesita además del rol.</summary>
public static class ClaimsDeSesion
{
    /// <summary>
    /// Identificador de la entidad asociada al usuario: el nutricionista o el paciente. La API lo emite como
    /// <c>entidad_id</c> (ADR-011).
    /// </summary>
    public const string EntidadId = "entidad_id";
}
