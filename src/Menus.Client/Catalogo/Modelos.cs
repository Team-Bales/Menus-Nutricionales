using System.ComponentModel.DataAnnotations;

namespace Menus.Client.Catalogo;

/// <summary>Elemento que se muestra en un selector de nomencladores.</summary>
public sealed record Nomenclador(Guid Id, string Nombre);

/// <summary>Resultado paginado que devuelve la API.</summary>
public sealed record Pagina<T>(IReadOnlyList<T> Data, int Total, int Page, int Size);

/// <summary>Dieta mostrada en un listado, con los conteos que requiere el catálogo.</summary>
public sealed record Dieta(Guid Id, string Nombre, Guid ProgramaAtencionId, int CantidadDeGrupos, int CantidadDeRestricciones);

/// <summary>Detalle de una dieta con sus grupos nutricionales y restricciones alimentarias.</summary>
public sealed record DietaDetalle(Guid Id, string Nombre, Guid ProgramaAtencionId, IReadOnlyList<GrupoCubierto> Grupos, IReadOnlyList<Guid> Restricciones);

/// <summary>
/// Disponibilidad calórica de una dieta (informe, «R1»; #395): por cada nivel calórico, los ítems del banco compatibles
/// con la dieta y los ítems de sus menús finales.
/// </summary>
/// <param name="DietaId">Identificador de la dieta.</param>
/// <param name="PorNivel">Los tres niveles del catálogo, en el orden en que los da la API (bajo, medio, alto).</param>
public sealed record DisponibilidadCalorica(Guid DietaId, IReadOnlyList<DisponibilidadPorNivel> PorNivel);

/// <summary>Disponibilidad de un nivel calórico para una dieta.</summary>
/// <param name="NivelCaloricoId">Identificador del nivel calórico.</param>
/// <param name="NivelCaloricoNombre">Nombre del nivel calórico.</param>
/// <param name="ItemsDelBanco">Ítems del banco cuyo grupo no prohíbe la dieta, en este nivel.</param>
/// <param name="ItemsEnMenusFinales">Ítems de este nivel incluidos en los menús finales de la dieta.</param>
public sealed record DisponibilidadPorNivel(Guid NivelCaloricoId, string NivelCaloricoNombre, int ItemsDelBanco, int ItemsEnMenusFinales);

/// <summary>Grupo nutricional cubierto por una dieta y el tipo de cobertura aplicado.</summary>
public sealed record GrupoCubierto(Guid GrupoNutricionalId, TipoCobertura Tipo);

/// <summary>Tipo de cobertura de un grupo nutricional en una dieta.</summary>
public enum TipoCobertura
{
    /// <summary>El grupo debe estar presente en el menú.</summary>
    Requerido,

    /// <summary>El grupo no debe estar presente en el menú.</summary>
    Restringido,
}

/// <summary>Catálogos institucionales que pueden administrarse desde la interfaz.</summary>
public enum TipoDeNomenclador
{
    /// <summary>Grupos nutricionales.</summary>
    GruposNutricionales,

    /// <summary>Restricciones alimentarias.</summary>
    RestriccionesAlimentarias,

    /// <summary>Programas de atención.</summary>
    ProgramasAtencion,

    /// <summary>Especialidades de nutricionistas.</summary>
    Especialidades,
}

/// <summary>Datos necesarios para agregar un grupo a la cobertura de una dieta.</summary>
public sealed class GrupoCubiertoFormulario
{
    /// <summary>Identificador del grupo nutricional.</summary>
    public Guid GrupoNutricionalId { get; set; }

    /// <summary>Tipo de cobertura que tendrá el grupo.</summary>
    public TipoCobertura Tipo { get; set; } = TipoCobertura.Requerido;
}

/// <summary>
/// Alta de una dieta (#425, RF-09): nombre, programa de atención, los grupos que cubre y sus restricciones. Como la API
/// (RK-07), exige al menos un grupo requerido.
/// </summary>
public sealed class DietaFormulario
{
    /// <summary>Nombre de la dieta.</summary>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Programa de atención al que pertenece.</summary>
    [Administracion.IdElegido(ErrorMessage = "Elige el programa de atención.")]
    public Guid ProgramaAtencionId { get; set; }

    /// <summary>Grupos nutricionales que cubre, con su tipo de cobertura.</summary>
    [AlMenosUnGrupoRequerido(ErrorMessage = "Agrega al menos un grupo requerido.")]
    public List<GrupoCubiertoFormulario> Grupos { get; set; } = [];

    /// <summary>Restricciones alimentarias que aplica.</summary>
    public List<Guid> Restricciones { get; set; } = [];
}

/// <summary>
/// Exige que la lista de grupos tenga al menos uno requerido (RK-07). Es un atributo y no
/// <see cref="IValidatableObject"/> para que se valide junto con los demás campos y el formulario muestre todos sus
/// errores a la vez: la validación por objeto solo corre si los campos ya son válidos.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AlMenosUnGrupoRequeridoAttribute : ValidationAttribute
{
    /// <inheritdoc/>
    public override bool IsValid(object? value)
        => value is IEnumerable<GrupoCubiertoFormulario> grupos && grupos.Any(g => g.Tipo == TipoCobertura.Requerido);
}

/// <summary>Los datos que se editan de una dieta ya creada: su nombre y su programa (#425).</summary>
public sealed class DatosDeDietaFormulario
{
    /// <summary>Nombre de la dieta.</summary>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Programa de atención al que pertenece.</summary>
    [Administracion.IdElegido(ErrorMessage = "Elige el programa de atención.")]
    public Guid ProgramaAtencionId { get; set; }
}

/// <summary>Una restricción alimentaria con los grupos nutricionales que excluye (relación «Excluye», #425).</summary>
/// <param name="Id">Identificador de la restricción.</param>
/// <param name="Nombre">Nombre de la restricción.</param>
/// <param name="GruposExcluidos">Los grupos que excluye.</param>
public sealed record RestriccionAlimentariaDetalle(Guid Id, string Nombre, IReadOnlyList<Nomenclador> GruposExcluidos);

/// <summary>Formulario mínimo para crear un elemento de nomenclador.</summary>
public sealed class NomencladorFormulario
{
    /// <summary>Nombre visible del elemento.</summary>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;
}

/// <summary>Alimento del catálogo.</summary>
public sealed record Alimento(Guid Id, string Nombre, Guid GrupoNutricionalId, Guid TipoPreparacionId, Guid NivelCaloricoId, Guid NutricionistaId);

/// <summary>Plato del catálogo, sin sus ingredientes.</summary>
public sealed record Plato(Guid Id, string Nombre, Guid GrupoNutricionalId, Guid TipoPreparacionId, Guid NivelCaloricoId, Guid NutricionistaId, int CantidadDeIngredientes);

/// <summary>Ingrediente de un plato.</summary>
public sealed record Ingrediente(Guid AlimentoId, string Nombre, decimal Cantidad);

/// <summary>Plato con su composición.</summary>
public sealed record PlatoDetalle(Guid Id, string Nombre, Guid GrupoNutricionalId, Guid TipoPreparacionId, Guid NivelCaloricoId, Guid NutricionistaId, IReadOnlyList<Ingrediente> Ingredientes);

/// <summary>Datos de clasificación compartidos por alimentos y platos.</summary>
public sealed class ClasificacionFormulario : IValidatableObject
{
    /// <summary>Nombre del alimento o plato; obligatorio, hasta 160 caracteres. Al editar no se envía.</summary>
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(160, ErrorMessage = "El nombre no puede superar 160 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Grupo nutricional elegido; <see cref="Guid.Empty"/> mientras no se elige.</summary>
    public Guid GrupoNutricionalId { get; set; }

    /// <summary>Tipo de preparación elegido; <see cref="Guid.Empty"/> mientras no se elige.</summary>
    public Guid TipoPreparacionId { get; set; }

    /// <summary>Nivel calórico elegido; <see cref="Guid.Empty"/> mientras no se elige.</summary>
    public Guid NivelCaloricoId { get; set; }

    /// <summary>Exige que las tres clasificaciones estén elegidas, con un mensaje por cada una que falte.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (GrupoNutricionalId == Guid.Empty)
        {
            yield return new("Selecciona un grupo nutricional.", [nameof(GrupoNutricionalId)]);
        }

        if (TipoPreparacionId == Guid.Empty)
        {
            yield return new("Selecciona un tipo de preparación.", [nameof(TipoPreparacionId)]);
        }

        if (NivelCaloricoId == Guid.Empty)
        {
            yield return new("Selecciona un nivel calórico.", [nameof(NivelCaloricoId)]);
        }
    }
}

/// <summary>Ingrediente editable antes de enviar un plato.</summary>
public sealed class IngredienteFormulario
{
    /// <summary>Alimento elegido; <see cref="Guid.Empty"/> mientras no se elige.</summary>
    public Guid AlimentoId { get; set; }

    /// <summary>Cantidad del alimento en el plato; tiene que ser mayor que cero.</summary>
    public decimal Cantidad { get; set; } = 1m;
}
