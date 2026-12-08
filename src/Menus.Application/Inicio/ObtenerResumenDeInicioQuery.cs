using Menus.Application.Comun;

namespace Menus.Application.Inicio;

/// <summary>Pide el resumen del inicio del usuario autenticado (#511).</summary>
public sealed record ObtenerResumenDeInicioQuery : IQuery<ResumenDeInicioDto>;
