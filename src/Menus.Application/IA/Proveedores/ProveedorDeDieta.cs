using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Nomenclators;
using Microsoft.Extensions.Options;

namespace Menus.Application.IA.Proveedores;

/// <summary>
/// Fuente <c>dieta</c> (#382, contrato de IA §4): la definición de la dieta del menú valorado.
/// </summary>
/// <remarks>
/// <para>
/// Dice sus grupos requeridos, sus restricciones alimentarias, los grupos que no puede tener (los restringidos más
/// los que excluyen sus restricciones) y cuántos ítems del banco son compatibles con ella en cada nivel calórico. Es
/// la misma disponibilidad que usa la generación de menús (R1, #101), y lo que <c>SugerirAcciones</c> necesita para
/// proponer cambios posibles (decisión del #382).
/// </para>
/// <para>
/// <b>Privacidad.</b> La dieta no se nombra. Su definición puede bastar para reconocer una dieta rara, así que aplica
/// la misma regla que <c>valoracion</c>, con <see cref="PrivacidadDeDieta"/>: si es una combinación rara y el paciente
/// no dio su consentimiento, devuelve un resultado sin bloque y con la advertencia de privacidad (decisión del #382).
/// </para>
/// </remarks>
/// <param name="valoraciones">Repositorio de valoraciones.</param>
/// <param name="menus">Repositorio de menús.</param>
/// <param name="dietas">Repositorio de dietas.</param>
/// <param name="items">Repositorio de alimentos y platos, para los compatibles por nivel calórico.</param>
/// <param name="grupos">Nomenclador de grupos nutricionales.</param>
/// <param name="restricciones">Nomenclador de restricciones alimentarias.</param>
/// <param name="conteo">Conteo de pacientes por rango de edad y dieta.</param>
/// <param name="opciones">Opciones de IA, de donde sale <see cref="IAOptions.KMinimo"/>.</param>
internal sealed class ProveedorDeDieta(
    IValoracionRepository valoraciones,
    IMenuRepository menus,
    IDietaRepository dietas,
    IItemAlimentarioRepository items,
    INomencladorRepository<GrupoNutricional> grupos,
    INomencladorRepository<RestriccionAlimentaria> restricciones,
    IConteoDePacientesPorDieta conteo,
    IOptions<IAOptions> opciones) : IProveedorDeContexto
{
    /// <summary>Nombre de la fuente.</summary>
    public const string NombreFuente = "dieta";

    /// <inheritdoc />
    public string Fuente => NombreFuente;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// Si el paciente de la valoración no está entre los pacientes del caso (ver
    /// <see cref="PrivacidadDeDieta.PacienteDelCaso"/>).
    /// </exception>
    public async Task<ResultadoDeContexto?> ConstruirAsync(ContextoDeCaso caso, CancellationToken ct = default)
    {
        if (await ReporteDelCaso.CargarAsync(caso, valoraciones, menus, ct) is not { } reporte
            || await dietas.GetConGruposYRestriccionesAsync(reporte.Menu.DietaId, ct) is not { } dieta)
        {
            return null;
        }

        var paciente = PrivacidadDeDieta.PacienteDelCaso(caso, reporte.Valoracion.PacienteId);
        var (_, generalizada, advertencias) = await PrivacidadDeDieta.TransformarAsync(
            paciente, caso, dieta.Nombre, opciones.Value.KMinimo, conteo, ct);
        if (generalizada)
        {
            return new ResultadoDeContexto(null, advertencias);
        }

        var nombresDeGrupos = (await grupos.ListAsync(ct)).ToDictionary(g => g.Id, g => g.Nombre);
        var nombresDeRestricciones = (await restricciones.ListAsync(ct)).ToDictionary(r => r.Id, r => r.Nombre);
        var prohibidos = await dietas.GetGruposProhibidosAsync(dieta.Id, ct);
        var compatibles = await items.ContarPorNivelCaloricoAsync(prohibidos, ct);

        var cifras = new Dictionary<string, double>(StringComparer.Ordinal);
        var partes = new List<string> { "Definición de la dieta del menú." };

        var requeridos = dieta.GruposNutricionales
            .Where(g => g.Tipo == TipoCobertura.Requerido)
            .Select(g => nombresDeGrupos.GetValueOrDefault(g.GrupoNutricionalId, "grupo sin nombre"));
        AgregarLista(partes, "Grupos requeridos", requeridos, "dieta.requeridos", cifras);

        var nombresDeLasRestricciones = dieta.Restricciones
            .Select(r => nombresDeRestricciones.GetValueOrDefault(r.RestriccionAlimentariaId, "restricción sin nombre"));
        AgregarLista(partes, "Restricciones alimentarias", nombresDeLasRestricciones, "dieta.restricciones", cifras);

        var noPermitidos = prohibidos.Select(g => nombresDeGrupos.GetValueOrDefault(g, "grupo sin nombre"));
        AgregarLista(partes, "Grupos que no puede tener (restringidos o excluidos por sus restricciones)", noPermitidos, "dieta.prohibidos", cifras);

        var niveles = NivelCalorico.Todos.Select(n =>
            $"{n.Nombre} {TextoDeBloque.Cantidad(compatibles.GetValueOrDefault(n.Id), "ítem", "ítems", $"dieta.compatibles.{n.Nombre}", cifras)}");
        partes.Add($"Ítems del banco compatibles con la dieta, por nivel calórico: {string.Join("; ", niveles)}.");

        return new ResultadoDeContexto(new BloqueDeContexto(NombreFuente, 1, string.Join(' ', partes), cifras), advertencias);
    }

    /// <summary>«Grupos requeridos: Cereales, Frutas.», en orden alfabético; nada si la lista está vacía.</summary>
    private static void AgregarLista(
        List<string> partes,
        string etiqueta,
        IEnumerable<string> nombres,
        string clave,
        Dictionary<string, double> cifras)
    {
        var lista = nombres.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (lista.Count == 0)
        {
            return;
        }

        var texto = string.Join(", ", lista);
        TextoDeBloque.NumerosDelTexto(texto, clave, cifras);
        partes.Add($"{etiqueta}: {texto}.");
    }
}
