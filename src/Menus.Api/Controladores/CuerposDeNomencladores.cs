namespace Menus.Api.Controladores;

/// <summary>
/// Cuerpo de <c>POST /api/nomencladores/restricciones-alimentarias/{id}/grupos-excluidos</c>: el grupo que pasa a
/// estar excluido. El id de la restricción va en la ruta (#425).
/// </summary>
/// <param name="GrupoNutricionalId">Identificador del grupo nutricional.</param>
public sealed record GrupoAExcluir(Guid GrupoNutricionalId);
