namespace Menus.Client.Inicio;

/// <summary>Resumen del inicio: las métricas que la API reserva al rol de la sesión (#511).</summary>
/// <param name="Metricas">Métricas en el orden en que se muestran.</param>
public sealed record ResumenDeInicio(IReadOnlyList<MetricaDeInicio> Metricas);

/// <summary>Una métrica del inicio.</summary>
/// <param name="Clave">Identificador estable de la métrica; decide el icono y el formato.</param>
/// <param name="Etiqueta">Nombre que se muestra.</param>
/// <param name="Valor">Valor numérico, o nulo si todavía no hay datos.</param>
/// <param name="Texto">Texto que acompaña al valor, cuando lo hay (por ejemplo, el nombre del resultado nutricional).</param>
public sealed record MetricaDeInicio(string Clave, string Etiqueta, decimal? Valor, string? Texto = null);
