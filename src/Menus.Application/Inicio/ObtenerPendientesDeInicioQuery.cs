using Menus.Application.Comun;

namespace Menus.Application.Inicio;

/// <summary>Pide la cola de pendientes del usuario autenticado (#512).</summary>
public sealed record ObtenerPendientesDeInicioQuery : IQuery<PendientesDeInicioDto>;
