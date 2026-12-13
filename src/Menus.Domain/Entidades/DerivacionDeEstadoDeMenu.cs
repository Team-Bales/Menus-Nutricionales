namespace Menus.Domain.Entidades;

/// <summary>
/// Regla única para derivar el <see cref="EstadoDeMenu"/> del dictamen (submodelo #7, §4). La usan el listado de
/// menús y las consultas que necesitan el estado, para que no puedan divergir.
/// </summary>
public static class DerivacionDeEstadoDeMenu
{
    /// <summary>Deriva el estado: sin dictamen, Pendiente; aprobado, Final; rechazado, Rechazado.</summary>
    /// <param name="aprobado">Aprobado del dictamen, o <see langword="null"/> si el menú no tiene dictamen.</param>
    /// <returns>El estado del menú.</returns>
    public static EstadoDeMenu Derivar(bool? aprobado) => aprobado switch
    {
        null => EstadoDeMenu.Pendiente,
        true => EstadoDeMenu.Final,
        false => EstadoDeMenu.Rechazado,
    };
}
