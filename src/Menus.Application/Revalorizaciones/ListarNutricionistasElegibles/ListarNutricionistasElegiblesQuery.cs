using Menus.Application.Comun;

namespace Menus.Application.Revalorizaciones.ListarNutricionistasElegibles;

/// <summary>
/// Los nutricionistas entre los que el paciente elige al ejecutor de su revalorización (#386).
/// </summary>
/// <remarks>
/// El enunciado dice que el paciente puede «especificar el nutricionista que ejecute esta tarea», sin restringir a
/// quién, y cualquier nutricionista puede resolverla: <c>RegistrarResultadoRevalorizacionHandler</c> solo exige que sea
/// el elegido. Por eso la lista es de todos los nutricionistas (decisión del #386).
/// </remarks>
public sealed record ListarNutricionistasElegiblesQuery : IQuery<IReadOnlyList<NutricionistaElegibleDto>>;

/// <summary>
/// Un nutricionista que el paciente puede elegir: solo lo necesario para elegirlo.
/// </summary>
/// <remarks>
/// No lleva las dietas autorizadas ni el cargo de jefe de nutrición, que trae la ficha completa del Admin
/// (<c>GET api/nutricionistas</c>): son datos del personal que el paciente no necesita para elegir.
/// </remarks>
/// <param name="Id">Identificador del nutricionista, el que se envía al solicitar la revalorización.</param>
/// <param name="Nombre">Nombre del nutricionista.</param>
public sealed record NutricionistaElegibleDto(Guid Id, string Nombre);
