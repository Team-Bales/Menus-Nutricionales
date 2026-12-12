using Menus.Application.Comun;
using Menus.Domain;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.Catalogo.Dietas;

/// <summary>
/// Catálogo de dietas en memoria para probar los manejadores del #63 sin EF Core (ADR-010, §9), igual que
/// <see cref="Alimentos.BancoFalso"/>.
/// </summary>
internal sealed class BancoDeDietasFalso
{
    public static readonly Guid ProgramaPediatria = Guid.Parse("33333333-0000-0000-0000-000000000001");
    public static readonly Guid ProgramaOncologia = Guid.Parse("33333333-0000-0000-0000-000000000002");
    public static readonly Guid GrupoCereales = Guid.Parse("11111111-0000-0000-0000-000000000001");
    public static readonly Guid GrupoFrutas = Guid.Parse("11111111-0000-0000-0000-000000000004");
    public static readonly Guid RestriccionSinGluten = Guid.Parse("22222222-0000-0000-0000-000000000001");

    public List<Dieta> Dietas { get; } = [];

    public List<Paciente> Pacientes { get; } = [];

    public List<Menu> Menus { get; } = [];

    public List<Nutricionista> Nutricionistas { get; } = [];

    public List<Usuario> Usuarios { get; } = [];

    /// <summary>Grupos que excluye cada restricción alimentaria (#101: <see cref="DietasFalsas.GetGruposProhibidosAsync"/>).</summary>
    public Dictionary<Guid, List<Guid>> GruposExcluidosPorRestriccion { get; } = [];

    /// <summary>Nivel calórico de cada ítem del banco (#101: <see cref="MenusFalsos.ContarItemsFinalesPorNivelCaloricoAsync"/>).</summary>
    public Dictionary<Guid, Guid> NivelesDeItems { get; } = [];

    public UnidadDeTrabajoFalsaDeDietas UnidadDeTrabajo { get; } = new();

    public DietasFalsas DietasRepo => new(this);

    public PacientesFalsos PacientesRepo => new(this);

    public MenusFalsos MenusRepo => new(this);

    public NutricionistasFalsos NutricionistasRepo => new(this);

    public UsuariosFalsos UsuariosRepo => new(this);

    /// <summary>Agrega un usuario con el correo indicado (#334: para resolver quién registró el consentimiento).</summary>
    public Usuario AgregarUsuario(string email, string rol = RolesUsuario.Nutricionista, Guid? entidadId = null)
        => AgregarUsuario(Guid.NewGuid(), email, rol, entidadId);

    /// <summary>Agrega un usuario con identificador, correo y rol indicados.</summary>
    public Usuario AgregarUsuario(Guid id, string email, string rol = RolesUsuario.Nutricionista, Guid? entidadId = null)
    {
        var usuario = Usuario.Crear(
            id,
            email,
            "$2a$12$hash-de-prueba",
            rol,
            rol == RolesUsuario.Admin ? null : entidadId ?? Guid.NewGuid());
        Usuarios.Add(usuario);
        return usuario;
    }

    /// <summary>Agrega un nutricionista autorizado para las dietas indicadas (#71, #98).</summary>
    public Nutricionista AgregarNutricionista(params Guid[] dietasAutorizadas)
    {
        var nutricionista = new Nutricionista(Guid.NewGuid(), "Nutricionista Falso", Guid.NewGuid());
        foreach (var dietaId in dietasAutorizadas)
        {
            nutricionista.AutorizarDieta(dietaId);
        }

        Nutricionistas.Add(nutricionista);
        return nutricionista;
    }

    /// <summary>Registra que una restricción alimentaria excluye un grupo nutricional.</summary>
    public void ExcluirGrupo(Guid restriccionAlimentariaId, Guid grupoNutricionalId)
    {
        if (!GruposExcluidosPorRestriccion.TryGetValue(restriccionAlimentariaId, out var grupos))
        {
            grupos = [];
            GruposExcluidosPorRestriccion[restriccionAlimentariaId] = grupos;
        }

        grupos.Add(grupoNutricionalId);
    }

    /// <summary>Registra el nivel calórico de un ítem del banco, para contarlo en los menús finales.</summary>
    public void RegistrarNivelDeItem(Guid itemId, Guid nivelCaloricoId) => NivelesDeItems[itemId] = nivelCaloricoId;

    /// <summary>Agrega una dieta con un grupo requerido, para que ya cumpla RK-07.</summary>
    public Dieta Agregar(string nombre, Guid? programa = null, Guid? grupoRequerido = null)
    {
        var dieta = new Dieta(Guid.NewGuid(), nombre, programa ?? ProgramaPediatria);
        dieta.AgregarGrupo(grupoRequerido ?? GrupoCereales, TipoCobertura.Requerido);
        Dietas.Add(dieta);
        return dieta;
    }

    /// <summary>Inscribe un paciente nuevo en la dieta, para que <c>GetByDietaAsync</c> la encuentre en uso.</summary>
    public void InscribirPaciente(Guid dietaId)
    {
        var paciente = new Paciente(Guid.NewGuid(), "Paciente Falso", 30, Guid.NewGuid());
        paciente.InscribirDieta(dietaId);
        Pacientes.Add(paciente);
    }

    /// <summary>Crea un menú de la dieta, para que <c>GetByDietaAsync</c> la encuentre en uso.</summary>
    public void CrearMenu(Guid dietaId)
    {
        var menu = new Menu(
            Guid.NewGuid(), dietaId, Guid.NewGuid(), DateTime.UtcNow.AddDays(-1), 1, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [GrupoCereales]);
        Menus.Add(menu);
    }
}

internal sealed class DietasFalsas(BancoDeDietasFalso banco) : IDietaRepository
{
    public Task<Dieta?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(banco.Dietas.Find(d => d.Id == id));

    public Task<IReadOnlyList<Dieta>> ListAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Dieta>>([.. banco.Dietas]);

    public Task AddAsync(Dieta entity, CancellationToken cancellationToken = default)
    {
        banco.Dietas.Add(entity);
        return Task.CompletedTask;
    }

    public void Remove(Dieta entity) => banco.Dietas.Remove(entity);

    public Task<Dieta?> GetConGruposYRestriccionesAsync(Guid id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<Dieta>> GetByProgramaAtencionAsync(Guid programaAtencionId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Dieta>>([.. banco.Dietas.Where(d => d.ProgramaAtencionId == programaAtencionId)]);

    public Task<(IReadOnlyList<Dieta> Dietas, int Total)> BuscarAsync(
        Guid? programaAtencionId,
        int pagina,
        int tamano,
        CancellationToken cancellationToken = default)
    {
        var filtradas = banco.Dietas
            .Where(d => programaAtencionId is null || d.ProgramaAtencionId == programaAtencionId)
            .OrderBy(d => d.Nombre, StringComparer.Ordinal)
            .ToList();

        IReadOnlyList<Dieta> enPagina = [.. filtradas.Skip((pagina - 1) * tamano).Take(tamano)];
        return Task.FromResult((enPagina, filtradas.Count));
    }

    public Task<IReadOnlyDictionary<Guid, ConteosDeDieta>> ContarRelacionesAsync(
        IReadOnlyCollection<Guid> dietaIds,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, ConteosDeDieta>>(dietaIds.ToDictionary(
            id => id,
            id =>
            {
                var dieta = banco.Dietas.Single(d => d.Id == id);
                return new ConteosDeDieta(dieta.GruposNutricionales.Count, dieta.Restricciones.Count);
            }));

    public Task<IReadOnlyList<Dieta>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Dieta>>([.. banco.Dietas.Where(d => ids.Contains(d.Id))]);

    public Task<IReadOnlyList<Guid>> GetGruposProhibidosAsync(Guid dietaId, CancellationToken cancellationToken = default)
    {
        var dieta = banco.Dietas.Find(d => d.Id == dietaId);
        if (dieta is null)
        {
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        }

        var restringidos = dieta.GruposNutricionales
            .Where(g => g.Tipo == TipoCobertura.Restringido)
            .Select(g => g.GrupoNutricionalId);

        var excluidos = dieta.Restricciones
            .SelectMany(r => banco.GruposExcluidosPorRestriccion.GetValueOrDefault(r.RestriccionAlimentariaId, []));

        return Task.FromResult<IReadOnlyList<Guid>>([.. restringidos.Union(excluidos)]);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> ListarNombresQueExigenGrupoConRestriccionAsync(Guid restriccionId, Guid grupoId, CancellationToken cancellationToken = default)
    {
        var nombres = banco.Dietas
            .Where(d => d.Restricciones.Any(r => r.RestriccionAlimentariaId == restriccionId)
                     && d.GruposNutricionales.Any(g => g.GrupoNutricionalId == grupoId && g.Tipo == TipoCobertura.Requerido))
            .Select(d => d.Nombre)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult<IReadOnlyList<string>>(nombres);
    }
}

internal sealed class PacientesFalsos(BancoDeDietasFalso banco) : IPacienteRepository
{
    public Task<Paciente?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(banco.Pacientes.Find(p => p.Id == id));

    public Task<IReadOnlyList<Paciente>> ListAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Paciente>>([.. banco.Pacientes]);

    public Task AddAsync(Paciente entity, CancellationToken cancellationToken = default)
    {
        banco.Pacientes.Add(entity);
        return Task.CompletedTask;
    }

    public void Remove(Paciente entity) => banco.Pacientes.Remove(entity);

    public Task<IReadOnlyList<Paciente>> GetBySalaAsync(Guid salaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Paciente>>([.. banco.Pacientes.Where(p => p.SalaId == salaId)]);

    public Task<IReadOnlyList<Paciente>> GetByDietaAsync(Guid dietaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Paciente>>([.. banco.Pacientes.Where(p => p.Dietas.Any(d => d.DietaId == dietaId))]);

    public Task<(IReadOnlyList<Paciente> Pacientes, int Total)> BuscarAsync(
        Guid? salaId,
        Guid? dietaId,
        int pagina,
        int tamano,
        CancellationToken cancellationToken = default)
    {
        var filtrados = banco.Pacientes
            .Where(p => salaId is null || p.SalaId == salaId)
            .Where(p => dietaId is null || p.Dietas.Any(d => d.DietaId == dietaId))
            .OrderBy(p => p.Nombre, StringComparer.Ordinal)
            .ToList();

        IReadOnlyList<Paciente> enPagina = [.. filtrados.Skip((pagina - 1) * tamano).Take(tamano)];
        return Task.FromResult((enPagina, filtrados.Count));
    }
}

internal sealed class MenusFalsos(BancoDeDietasFalso banco) : IMenuRepository
{
    public Task<Menu?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(banco.Menus.Find(m => m.Id == id));

    public Task<IReadOnlyList<Menu>> ListAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Menu>>([.. banco.Menus]);

    public Task AddAsync(Menu entity, CancellationToken cancellationToken = default)
    {
        banco.Menus.Add(entity);
        return Task.CompletedTask;
    }

    public void Remove(Menu entity) => banco.Menus.Remove(entity);

    public Task<IReadOnlyList<Menu>> GetByDietaAsync(Guid dietaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Menu>>([.. banco.Menus.Where(m => m.DietaId == dietaId)]);

    public Task<(IReadOnlyList<Menu> Menus, int Total)> BuscarAsync(
        Guid dietaId,
        EstadoDeMenu? estado,
        int pagina,
        int tamano,
        CancellationToken cancellationToken = default)
    {
        var filtrados = banco.Menus
            .Where(m => m.DietaId == dietaId)
            .Where(m => estado switch
            {
                EstadoDeMenu.Pendiente => m.EsPendiente,
                EstadoDeMenu.Final => m.EsFinal,
                EstadoDeMenu.Rechazado => m.EsRechazado,
                _ => true,
            })
            .ToList();

        IReadOnlyList<Menu> enLaPagina = [.. filtrados
            .OrderByDescending(m => m.FechaCreacion)
            .ThenBy(m => m.Id)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)];
        return Task.FromResult((enLaPagina, filtrados.Count));
    }

    public Task<IReadOnlyList<Menu>> GetByNutricionistaCreadorAsync(Guid nutricionistaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Menu>>([.. banco.Menus.Where(m => m.NutricionistaCreadorId == nutricionistaId)]);

    public Task<IReadOnlyList<Menu>> GetByPacienteAsync(Guid pacienteId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Menu>>(
        [
            .. banco.Menus
                .Where(m => m.Asignaciones.Any(a => a.PacienteId == pacienteId))
                .OrderByDescending(m => m.FechaCreacion)
                .ThenBy(m => m.Id),
        ]);

    public Task<IReadOnlyList<Menu>> GetFinalesByDietaAsync(Guid dietaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Menu>>([.. banco.Menus.Where(m => m.DietaId == dietaId && m.EsFinal)]);

    public Task<IReadOnlyList<Menu>> GetPendientesByDietaAsync(Guid dietaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Menu>>([.. banco.Menus.Where(m => m.DietaId == dietaId && m.EsPendiente)]);

    public Task<IReadOnlyDictionary<Guid, int>> ContarItemsFinalesPorNivelCaloricoAsync(Guid dietaId, CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, int> conteo = banco.Menus
            .Where(m => m.DietaId == dietaId && m.EsFinal)
            .SelectMany(m => m.Items)
            .Select(i => banco.NivelesDeItems[i.ItemId])
            .GroupBy(nivelId => nivelId)
            .ToDictionary(g => g.Key, g => g.Count());
        return Task.FromResult(conteo);
    }
}

internal sealed class NutricionistasFalsos(BancoDeDietasFalso banco) : INutricionistaRepository
{
    public Task<Nutricionista?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(banco.Nutricionistas.Find(n => n.Id == id));

    public Task<IReadOnlyList<Nutricionista>> ListAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Nutricionista>>([.. banco.Nutricionistas]);

    public Task AddAsync(Nutricionista entity, CancellationToken cancellationToken = default)
    {
        banco.Nutricionistas.Add(entity);
        return Task.CompletedTask;
    }

    public void Remove(Nutricionista entity) => banco.Nutricionistas.Remove(entity);

    public Task<IReadOnlyList<Nutricionista>> GetByDietaAsync(Guid dietaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Nutricionista>>(
            [.. banco.Nutricionistas.Where(n => n.DietasAutorizadas.Any(d => d.DietaId == dietaId))]);

    public Task<(IReadOnlyList<Nutricionista> Nutricionistas, int Total)> BuscarAsync(
        Guid? especialidadId,
        int pagina,
        int tamano,
        CancellationToken cancellationToken = default)
    {
        var filtrados = banco.Nutricionistas
            .Where(n => especialidadId is null || n.EspecialidadId == especialidadId)
            .OrderBy(n => n.Nombre, StringComparer.Ordinal)
            .ToList();

        IReadOnlyList<Nutricionista> enLaPagina = [.. filtrados.Skip((pagina - 1) * tamano).Take(tamano)];
        return Task.FromResult((enLaPagina, filtrados.Count));
    }
}

internal sealed class UsuariosFalsos(BancoDeDietasFalso banco) : IUsuarioRepository
{
    public Task<Usuario?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(banco.Usuarios.Find(u => u.Id == id));

    public Task<IReadOnlyList<Usuario>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Usuario>>([.. banco.Usuarios.Where(u => ids.Contains(u.Id))]);

    public Task<IReadOnlyList<Usuario>> ListAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Usuario>>([.. banco.Usuarios]);

    public Task AddAsync(Usuario entity, CancellationToken cancellationToken = default)
    {
        banco.Usuarios.Add(entity);
        return Task.CompletedTask;
    }

    public void Remove(Usuario entity) => banco.Usuarios.Remove(entity);

    public Task<Usuario?> GetByEmailAsync(string emailNormalizado, CancellationToken cancellationToken = default)
        => Task.FromResult(banco.Usuarios.Find(u => u.Email == emailNormalizado));

    public Task<bool> ExisteEmailAsync(string emailNormalizado, CancellationToken cancellationToken = default)
        => Task.FromResult(banco.Usuarios.Exists(u => u.Email == emailNormalizado));
}

internal sealed class UnidadDeTrabajoFalsaDeDietas : IUnitOfWork
{
    public int Confirmaciones { get; private set; }

    /// <summary>Si está, el commit lo lanza, como cuando un trigger de la base rechaza la operación.</summary>
    public Exception? ErrorAlConfirmar { get; set; }

    public Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        if (ErrorAlConfirmar is not null)
        {
            return Task.FromException<int>(ErrorAlConfirmar);
        }

        Confirmaciones++;
        return Task.FromResult(1);
    }
}
