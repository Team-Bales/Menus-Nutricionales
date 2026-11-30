namespace Menus.Client.PanelPaciente;

/// <summary>Un ítem aceptado o rechazado durante un servicio de menú.</summary>
public sealed record ConsumoDePaciente(Guid ItemId, string Nombre, bool Aceptacion);

/// <summary>Un menú servido al paciente, con sus consumos registrados.</summary>
public sealed record ServicioDePaciente(Guid MenuId, Guid DietaId, DateOnly Fecha, IReadOnlyList<ConsumoDePaciente> Consumos);

/// <summary>Resultado clínico de una valoración nutricional.</summary>
public sealed record ResultadoNutricional(Guid Id, string Nombre, int Valor);

/// <summary>Valoración de un menú asignado al paciente.</summary>
public sealed record ValoracionDePaciente(Guid Id, Guid MenuId, Guid PacienteId, Guid NutricionistaId, ResultadoNutricional Resultado, DateTime FechaValoracion);

/// <summary>Consumo que registra el propio paciente de un menú servido: el día y si aceptó cada ítem (RF-14, #385).</summary>
public sealed class ConsumoFormulario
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
