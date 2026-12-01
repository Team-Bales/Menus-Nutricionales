using Menus.Application.Comun;
using Menus.Application.Valoraciones;

namespace Menus.Application.Catalogo.Nomencladores.ResultadosNutricionales;

/// <summary>
/// Lista completa de los resultados nutricionales del catálogo cerrado (RD-14), de «Muy mala» (1) a «Excelente» (5):
/// las opciones con las que el nutricionista registra una valoración (RF-15).
/// </summary>
public sealed record ListarResultadosNutricionalesQuery : IQuery<IReadOnlyList<ResultadoNutricionalDto>>;
