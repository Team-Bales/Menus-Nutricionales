using Menus.Domain.Abstractions;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;

namespace Menus.Domain.Entidades;

/// <summary>
/// Elemento del banco de alimentos: un <see cref="Alimento"/> simple o un <see cref="Plato"/> compuesto.
/// Es la superclase de la generalización que reúne lo que los dos comparten: el nombre, la clasificación
/// por grupo nutricional, tipo de preparación y nivel calórico, y el nutricionista que lo describió.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué una generalización.</b> Alimento y plato tenían las mismas cuatro relaciones con las mismas
/// cardinalidades (<c>Pertenece</c>, <c>Corresponde</c>, <c>Tiene</c> y <c>Describe</c>), y además se
/// incluían en el menú por dos relaciones paralelas. El profesor lo señaló como estructura duplicada
/// (feedback del 19/10), y la orientación ya trata al plato como un alimento compuesto: «un alimento simple
/// puede describirse con pocos campos, mientras que un plato compuesto […] requiere una ficha
/// considerablemente más extensa». Con la superclase, cada relación existe una sola vez, el menú incluye
/// ítems y el paciente puede aceptar o rechazar un plato entero (<see cref="Consumo"/>).
/// </para>
/// <para>
/// <b>La especialización es total y disjunta:</b> todo ítem es un alimento o un plato, nunca los dos ni
/// ninguno. Por eso la clase es abstracta. Las subclases no tienen atributos propios: lo que las distingue
/// es la relación <c>Compone</c>, que va de un plato a un alimento simple (composición de un solo nivel,
/// RS-12). Por eso la persistencia usa una sola tabla con discriminador: es la traducción habitual de una
/// especialización así, y deja declarativas la totalidad y la disyunción.
/// </para>
/// <para>
/// El nombre es único entre todos los ítems, sin distinguir mayúsculas ni espacios sobrantes (RC-01): si un
/// plato es un alimento, «no existen alimentos duplicados» abarca a los dos. Lo comprueba
/// <see cref="Abstractions.Repositories.IItemAlimentarioRepository.ExisteNombreAsync"/> antes de registrar,
/// y la base lo garantiza con un índice único.
/// </para>
/// </remarks>
public abstract class ItemAlimentario : Entity<Guid>
{
    /// <summary>Valida y asigna los datos comunes a alimentos y platos.</summary>
    /// <param name="id">Identificador único del ítem.</param>
    /// <param name="nombre">Nombre del ítem (no vacío; único entre alimentos y platos, RC-01).</param>
    /// <param name="grupoNutricionalId">FK → GrupoNutricional (relación <c>Pertenece</c>).</param>
    /// <param name="tipoPreparacionId">
    /// FK → TipoPreparacion (relación <c>Corresponde</c>): uno de <see cref="TipoPreparacion.Todos"/> (RD-01).
    /// </param>
    /// <param name="nivelCaloricoId">
    /// FK → NivelCalorico (relación <c>Tiene</c>): uno de <see cref="NivelCalorico.Todos"/> (RD-02).
    /// </param>
    /// <param name="nutricionistaId">Nutricionista que describió el ítem (relación <c>Describe</c>).</param>
    /// <exception cref="DatoInvalidoException">
    /// Si <paramref name="nombre"/> es nulo o solo espacios, o si el tipo de preparación o el nivel calórico no
    /// son del catálogo.
    /// </exception>
    protected ItemAlimentario(
        Guid id,
        string nombre,
        Guid grupoNutricionalId,
        Guid tipoPreparacionId,
        Guid nivelCaloricoId,
        Guid nutricionistaId) : base(id)
    {
        DatoInvalidoException.SiVacio(nombre);
        ExigirCatalogo(tipoPreparacionId, nivelCaloricoId);

        Nombre = NormalizarNombre(nombre);
        GrupoNutricionalId = grupoNutricionalId;
        TipoPreparacionId = tipoPreparacionId;
        NivelCaloricoId = nivelCaloricoId;
        NutricionistaId = nutricionistaId;
    }

    /// <summary>Nombre del ítem (no vacío; único entre alimentos y platos, RC-01).</summary>
    /// <remarks>Se guarda normalizado: sin espacios al principio ni al final y con un solo espacio entre palabras.</remarks>
    public string Nombre { get; }

    private static readonly char[] EspaciosAscii = [' ', '\t', '\n', '\r', '\f', '\v'];

    /// <summary>
    /// Normaliza el nombre de un ítem: recorta los extremos y reduce cada racha de espacios (incluidos tabuladores
    /// y saltos de línea) a un solo espacio.
    /// </summary>
    /// <param name="nombre">Nombre tal como llega del formulario o de la API.</param>
    /// <returns>El nombre normalizado.</returns>
    /// <exception cref="ArgumentNullException">Si <paramref name="nombre"/> es nulo.</exception>
    /// <remarks>
    /// Solo los espacios ASCII, los mismos que trata el <c>\s</c> de la base (migración y CHECK). Un espacio no
    /// separable (U+00A0) no se colapsa: así lo que se guarda es lo que la base comprueba.
    /// </remarks>
    public static string NormalizarNombre(string nombre)
    {
        ArgumentNullException.ThrowIfNull(nombre);
        return string.Join(' ', nombre.Split(EspaciosAscii, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>FK → GrupoNutricional (relación <c>Pertenece</c>).</summary>
    public Guid GrupoNutricionalId { get; private set; }

    /// <summary>FK → TipoPreparacion (relación <c>Corresponde</c>).</summary>
    public Guid TipoPreparacionId { get; private set; }

    /// <summary>FK → NivelCalorico (relación <c>Tiene</c>).</summary>
    public Guid NivelCaloricoId { get; private set; }

    /// <summary>FK → Nutricionista que describió el ítem (relación <c>Describe</c>).</summary>
    public Guid NutricionistaId { get; }

    /// <summary>
    /// Cambia la clasificación del ítem: su grupo nutricional, su tipo de preparación y su nivel calórico.
    /// </summary>
    /// <remarks>
    /// Solo la cambia el nutricionista que describió el ítem (RS-02). El nombre, el descriptor y la clase no
    /// cambian; la clase, además, la protege la base (RS-13). Al cambiar el grupo o el nivel calórico cambia la
    /// disponibilidad calórica de las dietas, así que el caso de uso invalida su caché (informe, «Consultas
    /// recurrentes»).
    /// </remarks>
    /// <param name="nutricionistaId">Nutricionista que pide el cambio: tiene que ser el que describió el ítem.</param>
    /// <param name="grupoNutricionalId">Nuevo grupo nutricional.</param>
    /// <param name="tipoPreparacionId">Nuevo tipo de preparación: uno de <see cref="TipoPreparacion.Todos"/> (RD-01).</param>
    /// <param name="nivelCaloricoId">Nuevo nivel calórico: uno de <see cref="NivelCalorico.Todos"/> (RD-02).</param>
    /// <exception cref="ReglaDeNegocioException">Si quien lo pide no es el nutricionista que describió el ítem.</exception>
    /// <exception cref="DatoInvalidoException">Si el tipo de preparación o el nivel calórico no son del catálogo.</exception>
    public void Reclasificar(Guid nutricionistaId, Guid grupoNutricionalId, Guid tipoPreparacionId, Guid nivelCaloricoId)
    {
        if (nutricionistaId != NutricionistaId)
        {
            throw new ReglaDeNegocioException("Solo el nutricionista que describió el ítem puede clasificarlo (RS-02).", "RS-02");
        }

        ExigirCatalogo(tipoPreparacionId, nivelCaloricoId);

        GrupoNutricionalId = grupoNutricionalId;
        TipoPreparacionId = tipoPreparacionId;
        NivelCaloricoId = nivelCaloricoId;
    }

    /// <summary>Los catálogos cerrados: el tipo de preparación y el nivel calórico (RD-01, RD-02).</summary>
    private static void ExigirCatalogo(Guid tipoPreparacionId, Guid nivelCaloricoId)
    {
        if (!TipoPreparacion.Existe(tipoPreparacionId))
        {
            throw new DatoInvalidoException(nameof(tipoPreparacionId), $"{tipoPreparacionId} no es un tipo de preparación del catálogo.");
        }

        if (!NivelCalorico.Existe(nivelCaloricoId))
        {
            throw new DatoInvalidoException(nameof(nivelCaloricoId), $"{nivelCaloricoId} no es un nivel calórico del catálogo.");
        }
    }
}
