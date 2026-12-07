namespace Menus.Application.Inicio;

/// <summary>Resumen del inicio: las métricas que corresponden al rol de quien lo pide (#511).</summary>
/// <param name="Metricas">Métricas en el orden en que se muestran.</param>
public sealed record ResumenDeInicioDto(IReadOnlyList<MetricaDeInicioDto> Metricas);

/// <summary>Una métrica del inicio.</summary>
/// <param name="Clave">Identificador estable de la métrica (por ejemplo «revalorizaciones-pendientes»).</param>
/// <param name="Etiqueta">Nombre que se muestra.</param>
/// <param name="Valor">Valor numérico, o nulo si todavía no hay datos (por ejemplo, un promedio sin valoraciones).</param>
/// <param name="Texto">Texto que acompaña al valor, cuando lo hay (por ejemplo, el nombre del resultado nutricional).</param>
public sealed record MetricaDeInicioDto(string Clave, string Etiqueta, decimal? Valor, string? Texto = null);
