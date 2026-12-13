using Menus.Client.Valoraciones;

namespace Menus.Client.PanelPaciente;

// Los servicios con sus consumos (ServicioDePaciente, ConsumoDeServicio) y el resultado de una valoración
// (ResultadoNutricional) ya los definen GestionDeMenus (#390) y Valoraciones (#391), con la misma forma que devuelve la
// API: el panel usa esos. Tenerlos repetidos aquí hacía ambigua cada referencia, porque _Imports.razor importa los tres
// espacios de nombres.

/// <summary>
/// Valoración de un menú asignado al paciente. <c>RevalorizacionPendiente</c> dice si ya tiene una revalorización
/// pendiente (#497): el panel no ofrece pedir otra.
/// </summary>
public sealed record ValoracionDePaciente(Guid Id, Guid MenuId, Guid PacienteId, Guid NutricionistaId, ResultadoNutricional? Resultado, DateTime FechaValoracion, bool RevalorizacionPendiente = false);

/// <summary>Nutricionista al que el paciente puede pedir una revalorización (id y nombre, contrato mínimo de GET api/revalorizaciones/nutricionistas, #386).</summary>
public sealed record NutricionistaElegible(Guid Id, string Nombre);

/// <summary>Consumo que registra el propio paciente de un menú servido: el día y si aceptó cada ítem (RF-14, #385).</summary>
public sealed class ConsumoDelPacienteFormulario
{
    /// <summary>Día del servicio; no puede ser futuro ni anterior a la aprobación del menú (RS-14).</summary>
    public DateOnly Fecha { get; set; }

    /// <summary>Un elemento por cada ítem del menú.</summary>
    public List<ItemConsumido> Items { get; set; } = [];
}

/// <summary>Si el paciente aceptó un ítem del menú en un servicio.</summary>
public sealed class ItemConsumido
{
    /// <summary>Alimento o plato del menú.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Nombre del ítem, solo para mostrarlo; no se envía a la API.</summary>
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Si lo aceptó; por defecto, sí.</summary>
    public bool Aceptacion { get; set; } = true;
}
