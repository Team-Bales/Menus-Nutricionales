using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;

namespace Menus.Application.Comunicados;

internal sealed class ListarComunicadosHandler(IComunicadoRepository comunicados, IIdentidadAutenticada identidad)
    : IHandler<ListarComunicadosQuery, IReadOnlyList<ComunicadoDto>>
{
    /// <exception cref="AccesoDenegadoException">Si el rol no se conoce.</exception>
    public async Task<IReadOnlyList<ComunicadoDto>> HandleAsync(ListarComunicadosQuery solicitud, CancellationToken ct)
    {
        var destinatarios = Comunicado.DestinatariosDe(identidad.Rol);
        if (destinatarios.Count == 0)
        {
            throw new AccesoDenegadoException("Tu rol no recibe comunicados.");
        }

        var vigentes = await comunicados.ListarVigentesAsync(destinatarios, solicitud.Recientes, ct);
        return [.. vigentes.OrderByDescending(c => c.FechaPublicacion).Select(c => ComunicadoDto.Desde(c))];
    }
}

internal sealed class ListarTodosLosComunicadosHandler(IComunicadoRepository comunicados, IUsuarioRepository usuarios)
    : IHandler<ListarTodosLosComunicadosQuery, IReadOnlyList<ComunicadoDto>>
{
    public async Task<IReadOnlyList<ComunicadoDto>> HandleAsync(ListarTodosLosComunicadosQuery solicitud, CancellationToken ct)
    {
        var todos = await comunicados.ListAsync(ct);

        // Una sola consulta batch por todos los autores distintos (no una por autor).
        var autores = await usuarios.GetByIdsAsync([.. todos.Select(c => c.PublicadoPor).Distinct()], ct);
        var correos = autores.ToDictionary(u => u.Id, u => u.Email);

        return [.. todos.OrderByDescending(c => c.FechaPublicacion)
            .Select(c => ComunicadoDto.Desde(c, correos.GetValueOrDefault(c.PublicadoPor)))];
    }
}

internal sealed class PublicarComunicadoHandler(
    IComunicadoRepository comunicados,
    IIdentidadAutenticada identidad,
    IUnitOfWork unidadDeTrabajo) : IHandler<PublicarComunicadoCommand, IdCreadoDto>
{
    public async Task<IdCreadoDto> HandleAsync(PublicarComunicadoCommand solicitud, CancellationToken ct)
    {
        var comunicado = new Comunicado(
            Guid.NewGuid(),
            solicitud.Titulo,
            solicitud.Texto,
            Enum.Parse<DestinatarioDeComunicado>(solicitud.Destinatario),
            identidad.UsuarioId,
            DateTime.UtcNow);
        await comunicados.AddAsync(comunicado, ct);
        await unidadDeTrabajo.CommitAsync(ct);
        return new IdCreadoDto(comunicado.Id);
    }
}

internal sealed class EditarComunicadoHandler(IComunicadoRepository comunicados, IUnitOfWork unidadDeTrabajo)
    : IHandler<EditarComunicadoCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el comunicado no existe.</exception>
    public async Task<Unidad> HandleAsync(EditarComunicadoCommand solicitud, CancellationToken ct)
    {
        var comunicado = await comunicados.GetByIdAsync(solicitud.Id, ct)
            ?? throw new NoEncontradoException("comunicado", solicitud.Id);

        comunicado.Editar(solicitud.Titulo, solicitud.Texto, Enum.Parse<DestinatarioDeComunicado>(solicitud.Destinatario));
        await unidadDeTrabajo.CommitAsync(ct);
        return Unidad.Valor;
    }
}

internal sealed class RetirarComunicadoHandler(IComunicadoRepository comunicados, IUnitOfWork unidadDeTrabajo)
    : IHandler<RetirarComunicadoCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el comunicado no existe.</exception>
    public async Task<Unidad> HandleAsync(RetirarComunicadoCommand solicitud, CancellationToken ct)
    {
        var comunicado = await comunicados.GetByIdAsync(solicitud.Id, ct)
            ?? throw new NoEncontradoException("comunicado", solicitud.Id);

        comunicado.Retirar(DateTime.UtcNow);
        await unidadDeTrabajo.CommitAsync(ct);
        return Unidad.Valor;
    }
}
