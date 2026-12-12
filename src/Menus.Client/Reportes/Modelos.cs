namespace Menus.Client.Reportes;

/// <summary>
/// Orden de una tabla de reporte: la columna por la que se ordena y su dirección.
/// </summary>
/// <remarks>
/// El orden lo aplica la API (los seis endpoints de reportes ordenan por columna), así que la página solo guarda
/// este estado y lo envía en cada consulta. La columna viaja en camelCase, como la nombra la API.
/// </remarks>
/// <param name="Columna">Columna elegida, o <see langword="null"/> para el orden canónico del reporte.</param>
/// <param name="Direccion">Dirección: <c>asc</c> o <c>desc</c>.</param>
public sealed record OrdenDeReporte(string? Columna = null, string Direccion = "asc")
{
    /// <summary>Indica si hay una columna elegida.</summary>
    public bool TieneOrden => !string.IsNullOrWhiteSpace(Columna);

    /// <summary>
    /// Devuelve el orden que resulta de pulsar la cabecera de <paramref name="columna"/>: si ya era la columna
    /// activa, invierte la dirección; si no, ordena por ella de forma ascendente.
    /// </summary>
    /// <param name="columna">Columna pulsada, en camelCase.</param>
    /// <returns>El orden nuevo; no modifica el actual.</returns>
    public OrdenDeReporte AlPulsar(string columna)
        => Columna == columna
            ? this with { Direccion = Direccion == "asc" ? "desc" : "asc" }
            : new(columna, "asc");
}

/// <summary>Fila del reporte 1: menús generados automáticamente para una dieta.</summary>
/// <param name="MenuId">Identificador del menú.</param>
/// <param name="Creador">Nombre del nutricionista creador.</param>
/// <param name="FechaCreacion">Fecha y hora de creación.</param>
/// <param name="CantidadTotalAlimentos">Cantidad total de alimentos declarada para el menú.</param>
/// <param name="Distribucion">Distribución porcentual por tipo de preparación, como texto legible.</param>
/// <param name="GruposCubiertos">Grupos nutricionales cubiertos, como texto legible.</param>
public sealed record MenuAutomatico(
    Guid MenuId,
    string Creador,
    DateTimeOffset FechaCreacion,
    int CantidadTotalAlimentos,
    string Distribucion,
    string GruposCubiertos);

/// <summary>Fila del reporte 2: alimentos simples más usados en menús finales de una dieta.</summary>
/// <param name="AlimentoId">Identificador del alimento.</param>
/// <param name="Alimento">Nombre del alimento.</param>
/// <param name="NivelCalorico">Nivel calórico del alimento.</param>
/// <param name="GrupoNutricional">Grupo nutricional del alimento.</param>
/// <param name="MenusFinales">Cantidad de menús finales distintos que lo contienen.</param>
public sealed record AlimentoMasUsado(
    Guid AlimentoId,
    string Alimento,
    string NivelCalorico,
    string GrupoNutricional,
    long MenusFinales);

/// <summary>Fila del reporte 3: dictamen registrado por un revisor.</summary>
/// <param name="MenuId">Identificador del menú evaluado.</param>
/// <param name="Dieta">Nombre de la dieta del menú.</param>
/// <param name="Creador">Nombre del nutricionista creador del menú.</param>
/// <param name="FechaCreacion">Fecha de creación del menú.</param>
/// <param name="FechaValidacion">Fecha del dictamen.</param>
/// <param name="Aprobado">Si el dictamen aprobó el menú.</param>
/// <param name="Observaciones">Observaciones del revisor, si las hubo.</param>
/// <param name="MenuReemplazoId">Menú de reemplazo originado por un rechazo, si lo hubo.</param>
public sealed record Dictamen(
    Guid MenuId,
    string Dieta,
    string Creador,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaValidacion,
    bool Aprobado,
    string? Observaciones,
    Guid? MenuReemplazoId);

/// <summary>Fila del reporte 4: desempeño de los pacientes ante un menú, por ítem.</summary>
/// <param name="ItemId">Identificador del ítem (alimento o plato).</param>
/// <param name="Item">Nombre del ítem.</param>
/// <param name="Clase">Clase del ítem: <c>Alimento</c> o <c>Plato</c>.</param>
/// <param name="NivelCalorico">Nivel calórico del ítem.</param>
/// <param name="ServiciosConConsumo">Servicios en los que se registró consumo del ítem.</param>
/// <param name="Aceptaciones">Consumos aceptados.</param>
/// <param name="Rechazos">Consumos rechazados.</param>
/// <param name="TasaAceptacion">Proporción de aceptaciones sobre servicios con consumo, o <see langword="null"/> si no hubo consumos.</param>
public sealed record DesempenoItem(
    Guid ItemId,
    string Item,
    string Clase,
    string NivelCalorico,
    long ServiciosConConsumo,
    long Aceptaciones,
    long Rechazos,
    decimal? TasaAceptacion);

/// <summary>Fila del reporte 5.1: distribución porcentual de ítems por grupo nutricional.</summary>
/// <param name="DietaId">Identificador de la dieta.</param>
/// <param name="Dieta">Nombre de la dieta.</param>
/// <param name="GrupoNutricional">Nombre del grupo nutricional.</param>
/// <param name="Items">Cantidad de ítems en ese grupo.</param>
/// <param name="Porcentaje">Porcentaje sobre el total de ítems de la dieta.</param>
public sealed record ComparacionPorGrupo(
    Guid DietaId,
    string Dieta,
    string GrupoNutricional,
    long Items,
    decimal Porcentaje);

/// <summary>Fila del reporte 5.2: distribución porcentual de ítems por nivel calórico.</summary>
/// <param name="DietaId">Identificador de la dieta.</param>
/// <param name="Dieta">Nombre de la dieta.</param>
/// <param name="NivelCalorico">Nombre del nivel calórico.</param>
/// <param name="Items">Cantidad de ítems en ese nivel.</param>
/// <param name="Porcentaje">Porcentaje sobre el total de ítems de la dieta.</param>
public sealed record ComparacionPorNivel(
    Guid DietaId,
    string Dieta,
    string NivelCalorico,
    long Items,
    decimal Porcentaje);

/// <summary>Fila del reporte 5.3: criterios de equilibrio de un menú.</summary>
/// <param name="DietaId">Identificador de la dieta.</param>
/// <param name="Dieta">Nombre de la dieta.</param>
/// <param name="MenuId">Identificador del menú.</param>
/// <param name="Estado">Estado del menú.</param>
/// <param name="Items">Cantidad de ítems incluidos en el menú.</param>
/// <param name="CantidadDeclarada">Cantidad total de alimentos declarada para el menú.</param>
/// <param name="CantidadCumple">Si la cantidad de ítems coincide con la declarada.</param>
/// <param name="ProporcionesCumplen">Si se cumplen las proporciones por tipo de preparación.</param>
/// <param name="TiposFueraDeProporcion">Tipos de preparación que no cumplen la proporción, como texto legible.</param>
/// <param name="RequeridosCubiertos">Si todos los grupos requeridos están cubiertos.</param>
/// <param name="RequeridosFaltantes">Grupos requeridos no cubiertos, como texto legible.</param>
/// <param name="ProhibidosAusentes">Si no hay grupos prohibidos presentes.</param>
/// <param name="ProhibidosPresentes">Grupos prohibidos presentes, como texto legible.</param>
public sealed record CriteriosEquilibrio(
    Guid DietaId,
    string Dieta,
    Guid MenuId,
    string Estado,
    long Items,
    int CantidadDeclarada,
    bool CantidadCumple,
    bool ProporcionesCumplen,
    string? TiposFueraDeProporcion,
    bool RequeridosCubiertos,
    string? RequeridosFaltantes,
    bool ProhibidosAusentes,
    string? ProhibidosPresentes);

/// <summary>Respuesta del reporte 5: comparación de dietas en tres dimensiones.</summary>
/// <param name="PorGrupo">Distribución por grupo nutricional.</param>
/// <param name="PorNivel">Distribución por nivel calórico.</param>
/// <param name="Criterios">Criterios de equilibrio por menú.</param>
public sealed record ComparacionDietas(
    IReadOnlyList<ComparacionPorGrupo> PorGrupo,
    IReadOnlyList<ComparacionPorNivel> PorNivel,
    IReadOnlyList<CriteriosEquilibrio> Criterios);

/// <summary>Fila del reporte 6A: correlación de Spearman entre nivel calórico y resultado, por dieta.</summary>
/// <param name="DietaId">Identificador de la dieta.</param>
/// <param name="Dieta">Nombre de la dieta.</param>
/// <param name="MenusValorados">Cantidad de menús con valoraciones en el período.</param>
/// <param name="CoeficienteSpearman">Coeficiente de Spearman, o <see langword="null"/> si no es calculable.</param>
public sealed record CorrelacionPorDieta(
    Guid DietaId,
    string Dieta,
    long MenusValorados,
    decimal? CoeficienteSpearman);

/// <summary>Fila del reporte 6B: ítem con mayor tasa de rechazo.</summary>
/// <param name="ItemId">Identificador del ítem.</param>
/// <param name="Item">Nombre del ítem.</param>
/// <param name="Clase">Clase del ítem: <c>Alimento</c> o <c>Plato</c>.</param>
/// <param name="Descriptor">Nombre del nutricionista que describió el ítem.</param>
/// <param name="Consumos">Total de consumos registrados.</param>
/// <param name="Rechazos">Consumos rechazados.</param>
/// <param name="TasaRechazo">Proporción de rechazos sobre consumos.</param>
/// <param name="Dietas">Dietas donde el ítem tuvo rechazos, como texto legible.</param>
public sealed record ItemMasRechazado(
    Guid ItemId,
    string Item,
    string Clase,
    string Descriptor,
    long Consumos,
    long Rechazos,
    decimal TasaRechazo,
    string Dietas);

/// <summary>Fila del reporte 6C: paciente revalorizado frente al promedio de su sala.</summary>
/// <param name="RevalorizacionId">Identificador de la revalorización.</param>
/// <param name="PacienteId">Identificador del paciente.</param>
/// <param name="Paciente">Nombre del paciente.</param>
/// <param name="Sala">Nombre de la sala del paciente.</param>
/// <param name="Dieta">Nombre de la dieta del menú valorado.</param>
/// <param name="ValorRevalorizacion">Valor de la valoración generada por la revalorización.</param>
/// <param name="PromedioSala">Promedio de la sala en la misma dieta, o <see langword="null"/> si no hay.</param>
/// <param name="Diferencia">Diferencia con el promedio de la sala, o <see langword="null"/> si no hay promedio.</param>
public sealed record Revalorizado(
    Guid RevalorizacionId,
    Guid PacienteId,
    string Paciente,
    string Sala,
    string Dieta,
    int ValorRevalorizacion,
    decimal? PromedioSala,
    decimal? Diferencia);

/// <summary>Menú de una dieta con su número de consumos, para el selector del reporte de desempeño (#548).</summary>
/// <param name="MenuId">Identificador del menú.</param>
/// <param name="FechaCreacion">Fecha y hora de creación del menú.</param>
/// <param name="Estado">Estado del menú (<c>Pendiente</c>, <c>Final</c> o <c>Rechazado</c>).</param>
/// <param name="CantidadDeConsumos">Consumos registrados en el menú; 0 si nadie lo ha consumido.</param>
public sealed record MenuConConsumos(
    Guid MenuId,
    DateTimeOffset FechaCreacion,
    string Estado,
    int CantidadDeConsumos);

/// <summary>Respuesta del reporte 6: correlación nutricional en tres partes.</summary>
/// <param name="Correlaciones">Correlación de Spearman por dieta.</param>
/// <param name="ItemsMasRechazados">Top-10 de ítems con mayor tasa de rechazo.</param>
/// <param name="Revalorizaciones">Pacientes revalorizados frente al promedio de su sala.</param>
public sealed record CorrelacionNutricional(
    IReadOnlyList<CorrelacionPorDieta> Correlaciones,
    IReadOnlyList<ItemMasRechazado> ItemsMasRechazados,
    IReadOnlyList<Revalorizado> Revalorizaciones);

/// <summary>Barra de un gráfico: etiqueta y valor numérico.</summary>
/// <param name="Etiqueta">Texto que identifica la barra.</param>
/// <param name="Valor">Valor representado; se dibuja en proporción al mayor de la serie.</param>
public sealed record BarraDeGrafico(string Etiqueta, double Valor);

/// <summary>Porción de un gráfico de torta: etiqueta y valor numérico.</summary>
/// <param name="Etiqueta">Texto que identifica la porción.</param>
/// <param name="Valor">Valor representado; el ángulo depende de su proporción sobre el total.</param>
public sealed record PorcionDeGrafico(string Etiqueta, double Valor);

/// <summary>Colores de los gráficos, en el mismo orden para barras, tortas y leyendas.</summary>
internal static class PaletaDeGraficos
{
    private static readonly string[] Colores =
    [
        "#0b4338", "#2f8f6b", "#7bbf9a", "#c9a227", "#b5651d",
        "#3c6e9f", "#8a5a9b", "#a63d40", "#5c6b73", "#9aa5a0",
    ];

    /// <summary>Color que corresponde a la posición <paramref name="indice"/>, cíclicamente.</summary>
    /// <param name="indice">Posición de la serie.</param>
    /// <returns>Color en formato hexadecimal.</returns>
    public static string Color(int indice) => Colores[indice % Colores.Length];
}
