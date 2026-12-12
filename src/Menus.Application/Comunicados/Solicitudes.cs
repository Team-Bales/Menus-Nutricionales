using Menus.Application.Comun;

namespace Menus.Application.Comunicados;

/// <summary>Los comunicados vigentes dirigidos al rol de la sesión, del más reciente al más antiguo (#513).</summary>
/// <param name="Recientes">Cuántos de los más recientes devolver; si es nulo, todos.</param>
public sealed record ListarComunicadosQuery(int? Recientes = null) : IQuery<IReadOnlyList<ComunicadoDto>>;

/// <summary>Todos los comunicados, retirados incluidos, para administrarlos (#513).</summary>
public sealed record ListarTodosLosComunicadosQuery : IQuery<IReadOnlyList<ComunicadoDto>>;

/// <summary>Publica un comunicado.</summary>
/// <param name="Titulo">Título.</param>
/// <param name="Texto">Cuerpo.</param>
/// <param name="Destinatario">«Todos», «Personal» o «Pacientes».</param>
public sealed record PublicarComunicadoCommand(string Titulo, string Texto, string Destinatario) : ICommand<IdCreadoDto>;

/// <summary>Cambia un comunicado vigente.</summary>
/// <param name="Id">Comunicado.</param>
/// <param name="Titulo">Título nuevo.</param>
/// <param name="Texto">Cuerpo nuevo.</param>
/// <param name="Destinatario">«Todos», «Personal» o «Pacientes».</param>
public sealed record EditarComunicadoCommand(Guid Id, string Titulo, string Texto, string Destinatario) : ICommand<Unidad>;

/// <summary>Deja de mostrar un comunicado, sin borrarlo.</summary>
/// <param name="Id">Comunicado.</param>
public sealed record RetirarComunicadoCommand(Guid Id) : ICommand<Unidad>;
