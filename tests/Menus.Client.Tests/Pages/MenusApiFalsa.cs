using Menus.Client.Catalogo;
using Menus.Client.GestionDeMenus;
using Menus.Client.Services;

namespace Menus.Client.Tests.Pages;

/// <summary>Falso de <see cref="IMenusApi"/> para las pruebas bUnit de la generación de menús (#81).</summary>
internal sealed class MenusApiFalsa : IMenusApi
{
    public static readonly Guid MenuId = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    public static readonly Guid OtroMenuId = Guid.Parse("aaaaaaaa-2222-2222-2222-222222222222");

    public List<MenuResumen> Menus { get; set; } =
    [
        new(MenuId, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 15, 10, 30, 0, DateTimeKind.Utc),
            new(Guid.NewGuid(), "Ana Pérez"), true, 12, "Pendiente", null, null),
        new(OtroMenuId, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 10, 9, 0, 0, DateTimeKind.Utc),
            new(Guid.NewGuid(), "Luis García"), false, 8, "Final", null, null),
    ];

    public MenuDetalle Detalle { get; set; } = new(
        MenuId, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 15, 10, 30, 0, DateTimeKind.Utc),
        new(Guid.NewGuid(), "Ana Pérez"), true, 12, "Pendiente", null, null,
        [new(CatalogoApiFalsa.Tipo, "Plato fuerte", 1m)],
        [new(CatalogoApiFalsa.Grupo, "Cereales")],
        [new(CatalogoApiFalsa.AlimentoId, "Avena")]);

    /// <summary>Total que se declara en la página; por defecto coincide con los menús devueltos.</summary>
    public int? Total { get; set; }

    /// <summary>Si es verdadero, el listado por dieta devuelve solo la página pedida, como la API.</summary>
    public bool PaginarComoLaApi { get; set; }

    /// <summary>Si se asigna, el listado espera a que se complete: sirve para comprobar que la tabla no desaparece (#519).</summary>
    public TaskCompletionSource? PausaAlListar { get; set; }

    /// <summary>Errores que lanzan las operaciones: una <see cref="ApiException"/> o un fallo de conexión.</summary>
    public Exception? ErrorAlGenerar { get; set; }
    public Exception? ErrorAlListar { get; set; }
    public Exception? ErrorAlObtener { get; set; }

    // Dictamen del jefe de nutrición (#82).
    public (Guid MenuId, bool Aprobado, string? Observaciones)? UltimoDictamen { get; private set; }
    public Exception? ErrorAlValidar { get; set; }
    public TaskCompletionSource? PausaAlValidar { get; set; }
    public int Dictamenes { get; private set; }

    // Reemplazo de un menú rechazado (RF-11, #82).
    public (Guid MenuNuevo, Guid MenuRechazado)? UltimoReemplazo { get; private set; }
    public Exception? ErrorAlReemplazar { get; set; }

    /// <summary>Veces que se llamó a registrar un reemplazo, también las que terminaron en error.</summary>
    public int ReemplazosIntentados { get; private set; }

    public async Task ValidarAsync(Guid menuId, bool aprobado, DictamenFormulario formulario, CancellationToken ct = default)
    {
        Dictamenes++;
        if (PausaAlValidar is not null)
        {
            await PausaAlValidar.Task;
        }

        await Resultado(ErrorAlValidar, true);
        UltimoDictamen = (menuId, aprobado, formulario.Observaciones);
        Detalle = Detalle with
        {
            Estado = aprobado ? "Final" : "Rechazado",
            Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), DateTime.UtcNow, aprobado, formulario.Observaciones),
        };
    }

    public async Task RegistrarReemplazoAsync(Guid menuNuevoId, Guid menuRechazadoId, CancellationToken ct = default)
    {
        ReemplazosIntentados++;
        await Resultado(ErrorAlReemplazar, true);
        UltimoReemplazo = (menuNuevoId, menuRechazadoId);
        Menus = [.. Menus.Select(m => m.Id == menuNuevoId ? m with { ReemplazaA = menuRechazadoId } : m)];
    }

    // Menús asignados y servicios del paciente (#390).
    public List<MenuDetalle> MenusDelPaciente { get; set; } = [];
    public List<ServicioDePaciente> ServiciosDelPaciente { get; set; } = [];
    public Exception? ErrorAlListarDelPaciente { get; set; }
    public Exception? ErrorAlAsignar { get; set; }
    public Exception? ErrorAlRegistrarServicio { get; set; }
    public TaskCompletionSource? PausaAlListarDelPaciente { get; set; }
    public TaskCompletionSource? PausaAlAsignar { get; set; }
    public int ListadosDelPaciente { get; private set; }
    public int Asignaciones { get; private set; }

    public (Guid MenuId, Guid PacienteId)? UltimaAsignacion { get; private set; }
    public (Guid MenuId, Guid PacienteId, ServicioFormulario Servicio)? UltimoServicio { get; private set; }
    public List<Guid> DietasConsultadas { get; } = [];

    /// <summary>Un menú con dos ítems (Avena y Guiso), como lo devuelve la API.</summary>
    public static MenuDetalle MenuAsignado(Guid id, string estado = "Final", Guid? dieta = null, DateTime? aprobadoEl = null) => new(
        id, dieta ?? CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 10, 9, 0, 0, DateTimeKind.Utc),
        new(Guid.NewGuid(), "Luis García"), true, 2, estado,
        aprobadoEl is { } fecha ? new DictamenDelMenu(new(Guid.NewGuid(), "Marta Ruiz"), fecha, true, null) : null, null,
        [new(CatalogoApiFalsa.Tipo, "Plato fuerte", 1m)],
        [new(CatalogoApiFalsa.Grupo, "Cereales")],
        [new(CatalogoApiFalsa.AlimentoId, "Avena"), new(CatalogoApiFalsa.PlatoId, "Guiso")]);

    public async Task<IReadOnlyList<MenuDetalle>> ListarDePacienteAsync(Guid pacienteId, CancellationToken ct = default)
    {
        ListadosDelPaciente++;
        if (PausaAlListarDelPaciente is not null)
        {
            await PausaAlListarDelPaciente.Task;
        }

        return await Resultado<IReadOnlyList<MenuDetalle>>(ErrorAlListarDelPaciente, [.. MenusDelPaciente]);
    }

    public Task<IReadOnlyList<ServicioDePaciente>> ListarServiciosDePacienteAsync(Guid pacienteId, CancellationToken ct = default)
        => Resultado<IReadOnlyList<ServicioDePaciente>>(ErrorAlListarDelPaciente, [.. ServiciosDelPaciente]);

    public async Task AsignarAsync(Guid menuId, Guid pacienteId, CancellationToken ct = default)
    {
        Asignaciones++;
        if (PausaAlAsignar is not null)
        {
            await PausaAlAsignar.Task;
        }

        await Resultado(ErrorAlAsignar, true);
        UltimaAsignacion = (menuId, pacienteId);
        MenusDelPaciente.Add(MenuAsignado(menuId));
    }

    public async Task RegistrarServicioAsync(Guid menuId, Guid pacienteId, ServicioFormulario servicio, CancellationToken ct = default)
    {
        await Resultado(ErrorAlRegistrarServicio, true);
        UltimoServicio = (menuId, pacienteId, servicio);
        ServiciosDelPaciente.Add(new(menuId, CatalogoApiFalsa.DietaId, servicio.Fecha,
            [.. servicio.Consumos.Select(c => new ConsumoDeServicio(c.ItemId, c.Nombre, c.Aceptacion))]));
    }

    public SolicitudDeGeneracion? UltimaSolicitud { get; private set; }
    public (Guid DietaId, int Page, int Size)? UltimaConsulta { get; private set; }
    public List<Guid> DetallesPedidos { get; } = [];
    public List<string> AdvertenciasConfeccion { get; set; } = [];

    public Task<Guid> GenerarAutomaticamenteAsync(SolicitudDeGeneracion solicitud, CancellationToken ct = default)
        => Resultado(ErrorAlGenerar, solicitud);


    public (Guid DietaId, IReadOnlyList<Guid> ItemIds, Guid? MenuRechazadoId)? UltimaConfeccion { get; private set; }
    public Exception? ErrorAlConfeccionar { get; set; }
    public TaskCompletionSource? PausaAlConfeccionar { get; set; }
    public int Confecciones { get; private set; }

    public async Task<ConfeccionMenuManualResultado> ConfeccionarMenuManualAsync(
        Guid dietaId,
        IReadOnlyList<Guid> itemIds,
        Guid? menuRechazadoId = null,
        CancellationToken ct = default)
    {
        Confecciones++;
        if (PausaAlConfeccionar is not null)
        {
            await PausaAlConfeccionar.Task;
        }

        await Resultado(ErrorAlConfeccionar, true);
        UltimaConfeccion = (dietaId, itemIds, menuRechazadoId);
        return new ConfeccionMenuManualResultado(MenuId, AdvertenciasConfeccion);
    }

    public async Task<Pagina<MenuResumen>> ListarPorDietaAsync(Guid dietaId, int page, int size, CancellationToken ct = default)
    {
        UltimaConsulta = (dietaId, page, size);
        DietasConsultadas.Add(dietaId);
        if (PausaAlListar is not null)
        {
            await PausaAlListar.Task;
        }

        var total = Total ?? Menus.Count;
        IReadOnlyList<MenuResumen> datos = PaginarComoLaApi ? [.. Menus.Skip((page - 1) * size).Take(size)] : [.. Menus];
        return await Resultado(ErrorAlListar, new Pagina<MenuResumen>(datos, total, page, size));
    }

    /// <summary>Si no es nulo, el detalle no responde hasta que se complete: deja ver el estado de carga.</summary>
    public TaskCompletionSource? PausaAlObtener { get; set; }

    public async Task<MenuDetalle> ObtenerAsync(Guid id, CancellationToken ct = default)
    {
        DetallesPedidos.Add(id);
        if (PausaAlObtener is not null)
        {
            await PausaAlObtener.Task;
        }

        return await Resultado(ErrorAlObtener, Detalle);
    }

    private async Task<Guid> Resultado(Exception? error, SolicitudDeGeneracion solicitud)
    {
        await Task.Yield();
        if (error is not null)
        {
            throw error;
        }

        UltimaSolicitud = solicitud;
        return MenuId;
    }

    private static async Task<T> Resultado<T>(Exception? error, T valor)
    {
        await Task.Yield();
        if (error is not null)
        {
            throw error;
        }

        return valor;
    }
}
