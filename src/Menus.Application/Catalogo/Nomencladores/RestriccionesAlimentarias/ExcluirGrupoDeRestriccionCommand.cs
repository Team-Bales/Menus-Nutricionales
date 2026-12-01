using FluentValidation;
using Menus.Application.Catalogo.Dietas.DisponibilidadCalorica;
using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Catalogo.Nomencladores.RestriccionesAlimentarias;

/// <summary>
/// Registra que una restricción alimentaria excluye un grupo nutricional (relación <c>Excluye</c>, RF-09, #425).
/// Idempotente: si ya lo excluye, no hace nada.
/// </summary>
/// <param name="RestriccionId">Identificador de la restricción.</param>
/// <param name="GrupoNutricionalId">Identificador del grupo que pasa a estar excluido.</param>
public sealed record ExcluirGrupoDeRestriccionCommand(Guid RestriccionId, Guid GrupoNutricionalId) : ICommand<Unidad>;

/// <summary>
/// Agrega la exclusión y, como cambia los grupos prohibidos de todas las dietas que declaran la restricción, invalida
/// su disponibilidad calórica (informe, R1: «cambio en los grupos que excluye una restricción»).
/// </summary>
/// <remarks>
/// Que una dieta no exija cubrir un grupo que una de sus restricciones excluye (RS-11) lo comprueba la base con un
/// trigger: si se viola, el commit falla y la API responde 409.
/// </remarks>
internal sealed class ExcluirGrupoDeRestriccionHandler(
    IRestriccionAlimentariaRepository restricciones,
    INomencladorRepository<GrupoNutricional> grupos,
    IDietaRepository dietas,
    IUnitOfWork unidadDeTrabajo,
    ICache cache) : IHandler<ExcluirGrupoDeRestriccionCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si la restricción o el grupo no existen.</exception>
    public async Task<Unidad> HandleAsync(ExcluirGrupoDeRestriccionCommand solicitud, CancellationToken ct)
    {
        var restriccion = await restricciones.GetConExclusionesAsync(solicitud.RestriccionId, ct)
            ?? throw new NoEncontradoException("restricción alimentaria", solicitud.RestriccionId);
        _ = await grupos.GetByIdAsync(solicitud.GrupoNutricionalId, ct)
            ?? throw new NoEncontradoException("grupo nutricional", solicitud.GrupoNutricionalId);

        if (restriccion.GruposExcluidos.Any(e => e.GrupoNutricionalId == solicitud.GrupoNutricionalId))
        {
            return Unidad.Valor;
        }

        restriccion.ExcluirGrupo(solicitud.GrupoNutricionalId);
        await unidadDeTrabajo.CommitAsync(ct);
        await CacheDeDisponibilidadCalorica.InvalidarTodasAsync(dietas, cache, ct);
        return Unidad.Valor;
    }
}

/// <summary>Forma de la entrada de <see cref="ExcluirGrupoDeRestriccionCommand"/> (ADR-010, §3).</summary>
internal sealed class ExcluirGrupoDeRestriccionValidator : AbstractValidator<ExcluirGrupoDeRestriccionCommand>
{
    public ExcluirGrupoDeRestriccionValidator()
        => RuleFor(c => c.GrupoNutricionalId).NotEmpty().WithMessage("El grupo nutricional es obligatorio.");
}
