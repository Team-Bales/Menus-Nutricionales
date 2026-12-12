using FluentValidation;
using Menus.Application.Catalogo.Dietas.DisponibilidadCalorica;
using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Excepciones;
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
/// Antes de excluir, comprueba RS-11 en la aplicación: si alguna dieta declara la restricción y exige el grupo
/// como <c>Requerido</c>, lanza <see cref="ReglaDeNegocioException"/> con código <c>RS-11</c>. El trigger
/// <c>trg_r9_04_excluye</c> queda en la base como respaldo.
/// </remarks>
internal sealed class ExcluirGrupoDeRestriccionHandler(
    IRestriccionAlimentariaRepository restricciones,
    INomencladorRepository<GrupoNutricional> grupos,
    IDietaRepository dietas,
    IUnitOfWork unidadDeTrabajo,
    ICache cache) : IHandler<ExcluirGrupoDeRestriccionCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si la restricción o el grupo no existen.</exception>
    /// <exception cref="ReglaDeNegocioException">Si alguna dieta exige el grupo como Requerido (RS-11).</exception>
    public async Task<Unidad> HandleAsync(ExcluirGrupoDeRestriccionCommand solicitud, CancellationToken ct)
    {
        var restriccion = await restricciones.GetConExclusionesAsync(solicitud.RestriccionId, ct)
            ?? throw new NoEncontradoException("restricción alimentaria", solicitud.RestriccionId);
        var grupo = await grupos.GetByIdAsync(solicitud.GrupoNutricionalId, ct)
            ?? throw new NoEncontradoException("grupo nutricional", solicitud.GrupoNutricionalId);

        if (restriccion.GruposExcluidos.Any(e => e.GrupoNutricionalId == solicitud.GrupoNutricionalId))
        {
            return Unidad.Valor;
        }

        // RS-11: comprobar si alguna dieta exige este grupo como Requerido con esta restricción.
        var dietasQueExigen = await dietas.ListarNombresQueExigenGrupoConRestriccionAsync(
            solicitud.RestriccionId, solicitud.GrupoNutricionalId, ct);

        if (dietasQueExigen.Count > 0)
        {
            var mensaje = dietasQueExigen.Count == 1
                ? $"No se puede excluir «{grupo.Nombre}»: lo exige la dieta {dietasQueExigen[0]}."
                : $"No se puede excluir «{grupo.Nombre}»: lo exigen las dietas {string.Join(", ", dietasQueExigen)}.";
            throw new ReglaDeNegocioException(mensaje, "RS-11");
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
