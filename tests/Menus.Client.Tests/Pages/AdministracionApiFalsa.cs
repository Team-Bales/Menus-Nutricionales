using System.Net;
using Menus.Client.Administracion;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Pages;

/// <summary>Falso del adaptador administrativo para las páginas de los issues #76 y #77.</summary>
internal sealed class AdministracionApiFalsa : IAdministracionApi
{
    public static readonly Guid NutricionistaId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    public static readonly Guid SalaId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    public static readonly Guid PacienteId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    public List<Nutricionista> Nutricionistas { get; set; } = [new(NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, false)];
    public NutricionistaDetalle Detalle { get; set; } = new(NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, false, [new(CatalogoApiFalsa.DietaId)]);
    public List<Sala> Salas { get; set; } = [new(SalaId, "Sala 101")];
    public List<Paciente> Pacientes { get; set; } = [new(PacienteId, "Yudivián Almeida", 45, SalaId)];
    public HashSet<Guid> PacientesSinDetalle { get; } = [];
    public PacienteDetalle DetalleDelPaciente { get; set; } = new(PacienteId, "Yudivián Almeida", 45, new(SalaId, "Sala 101"), [new(CatalogoApiFalsa.DietaId, "Dieta basal")]);
    public Dictionary<Guid, int> PacientesPorSala { get; } = new() { [SalaId] = 2 };
    public ApiException? Error { get; set; }
    public ApiException? ErrorAlListarPacientes { get; set; }
    public ApiException? ErrorAlInscribir { get; set; }
    public ApiException? ErrorAlDesinscribir { get; set; }
    public ApiException? ErrorAlRegistrarConsentimiento { get; set; }
    public ApiException? ErrorAlRevocarConsentimiento { get; set; }
    public int RegistrosDeConsentimiento { get; private set; }
    public int RevocacionesDeConsentimiento { get; private set; }
    public ApiException? ErrorAlListarNutricionistas { get; set; }
    public ApiException? ErrorAlListarSalas { get; set; }
    public Exception? ErrorDeConexion { get; set; }
    public Exception? ErrorDeConexionAlListarNutricionistas { get; set; }
    public ApiException? ErrorAlGuardarSala { get; set; }
    public ApiException? ErrorAlEliminarSala { get; set; }
    public (Guid? Especialidad, int Page, int Size)? UltimaConsultaNutricionistas { get; private set; }

    /// <summary>Si es verdadero, el listado de nutricionistas devuelve solo la página pedida, como la API.</summary>
    public bool PaginarNutricionistasComoLaApi { get; set; }
    public (Guid? Sala, Guid? Dieta, int Page, int Size)? UltimaConsultaPacientes { get; private set; }

    /// <summary>Totales que declaran los listados; por defecto coinciden con los datos devueltos.</summary>
    public int? TotalNutricionistas { get; set; }
    public int? TotalPacientes { get; set; }

    // Si se asigna, el listado de nutricionistas espera a que se complete: sirve para comprobar que la tabla no desaparece (#519).
    public TaskCompletionSource? PausaAlListarNutricionistas { get; set; }
    public Guid? NutricionistaConsultado { get; private set; }
    public Guid? PacienteConsultado { get; private set; }
    public (Guid NutricionistaId, Guid DietaId)? UltimaAutorizacion { get; private set; }
    public (Guid Id, NutricionistaEdicionFormulario Formulario)? NutricionistaActualizado { get; private set; }
    public (Guid Id, PacienteEdicionFormulario Formulario)? PacienteActualizado { get; private set; }
    public ApiException? ErrorAlActualizar { get; set; }
    public Exception? ErrorDeConexionAlActualizar { get; set; }
    public TaskCompletionSource? PausaAlActualizar { get; set; }
    public int Actualizaciones { get; private set; }
    public (Guid NutricionistaId, Guid DietaId)? UltimaRevocacion { get; private set; }
    public (Guid PacienteId, Guid DietaId)? UltimaInscripcion { get; private set; }
    public (Guid PacienteId, Guid DietaId)? UltimaDesinscripcion { get; private set; }
    public Guid? UltimoJefe { get; private set; }
    public Guid? UltimoJefeRetirado { get; private set; }
    public ApiException? ErrorAlRetirarJefe { get; set; }
    public TaskCompletionSource? PausaAlRetirarJefe { get; set; }
    public int RetirosDeJefatura { get; private set; }
    public string? SalaCreada { get; private set; }
    public (Guid Id, string Nombre)? SalaActualizada { get; private set; }
    public Guid? SalaEliminada { get; private set; }
    public static readonly Guid NutricionistaCreadoId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    public static readonly Guid PacienteCreadoId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    public ApiException? ErrorAlRegistrar { get; set; }
    public Exception? ErrorDeConexionAlRegistrar { get; set; }

    // Si se asigna, el registro espera a que se complete: sirve para probar el doble envío.
    public TaskCompletionSource? PausaAlRegistrar { get; set; }
    public NutricionistaNuevoFormulario? NutricionistaRegistrado { get; private set; }
    public PacienteNuevoFormulario? PacienteRegistrado { get; private set; }
    public int Registros { get; private set; }

    public async Task<Pagina<Nutricionista>> ListarNutricionistasAsync(Guid? especialidadId, int page, int size, CancellationToken ct = default)
    {
        UltimaConsultaNutricionistas = (especialidadId, page, size);
        if (PausaAlListarNutricionistas is not null)
        {
            await PausaAlListarNutricionistas.Task;
        }

        if (ErrorDeConexionAlListarNutricionistas is not null)
        {
            throw ErrorDeConexionAlListarNutricionistas;
        }

        IReadOnlyList<Nutricionista> datos = PaginarNutricionistasComoLaApi
            ? [.. Nutricionistas.Skip((page - 1) * size).Take(size)]
            : [.. Nutricionistas];
        return await Resultado(ErrorAlListarNutricionistas ?? Error, new Pagina<Nutricionista>(datos, TotalNutricionistas ?? Nutricionistas.Count, page, size));
    }

    public Task<Pagina<Paciente>> ListarPacientesAsync(Guid? salaId, Guid? dietaId, int page, int size, CancellationToken ct = default)
    {
        UltimaConsultaPacientes = (salaId, dietaId, page, size);
        var filtrados = Pacientes.Where(p => salaId is null || p.SalaId == salaId).ToList();
        return ListarPacientesPausado(salaId, dietaId, page, size, filtrados);
    }

    public TaskCompletionSource? PausaAlListarPacientes { get; set; }

    private async Task<Pagina<Paciente>> ListarPacientesPausado(Guid? salaId, Guid? dietaId, int page, int size, List<Paciente> filtrados)
    {
        if (PausaAlListarPacientes is not null)
        {
            await PausaAlListarPacientes.Task;
        }

        return await Resultado(ErrorAlListarPacientes, new Pagina<Paciente>(filtrados, TotalPacientes ?? filtrados.Count, page, size));
    }

    public Task<PacienteDetalle> ObtenerPacienteAsync(Guid id, CancellationToken ct = default)
    {
        PacienteConsultado = id;
        var paciente = Pacientes.FirstOrDefault(p => p.Id == id);
        return ObtenerPacientePausado(paciente, paciente is null || PacientesSinDetalle.Contains(id)
            ? DetalleDelPaciente
            : DetalleDelPaciente with { Id = paciente.Id, Nombre = paciente.Nombre, Edad = paciente.Edad });
    }

    public TaskCompletionSource? PausaAlObtenerPaciente { get; set; }

    private async Task<PacienteDetalle> ObtenerPacientePausado(Paciente? paciente, PacienteDetalle detalle)
    {
        if (PausaAlObtenerPaciente is not null)
        {
            await PausaAlObtenerPaciente.Task;
        }

        return await Resultado(paciente is null || PacientesSinDetalle.Contains(paciente.Id) ? DetalleDelPaciente : detalle);
    }

    public Task InscribirPacienteEnDietaAsync(Guid pacienteId, Guid dietaId, CancellationToken ct = default)
    {
        UltimaInscripcion = (pacienteId, dietaId);
        return Resultado(ErrorAlInscribir);
    }

    public Task DesinscribirPacienteDeDietaAsync(Guid pacienteId, Guid dietaId, CancellationToken ct = default)
    {
        UltimaDesinscripcion = (pacienteId, dietaId);
        return Resultado(ErrorAlDesinscribir);
    }

    public Task RegistrarConsentimientoIAAsync(Guid pacienteId, CancellationToken ct = default)
    {
        RegistrosDeConsentimiento++;
        if (ErrorAlRegistrarConsentimiento is not null)
        {
            return Resultado(ErrorAlRegistrarConsentimiento);
        }

        DetalleDelPaciente = DetalleDelPaciente with
        {
            ConsentimientoIA = new(true, DateTime.UtcNow, Guid.NewGuid(), "nutri@centro.test"),
        };
        return Resultado();
    }

    public Task RevocarConsentimientoIAAsync(Guid pacienteId, CancellationToken ct = default)
    {
        RevocacionesDeConsentimiento++;
        if (ErrorAlRevocarConsentimiento is not null)
        {
            return Resultado(ErrorAlRevocarConsentimiento);
        }

        DetalleDelPaciente = DetalleDelPaciente with
        {
            ConsentimientoIA = new(false, DateTime.UtcNow, Guid.NewGuid(), "nutri@centro.test"),
        };
        return Resultado();
    }

    public Task<NutricionistaDetalle> ObtenerNutricionistaAsync(Guid id, CancellationToken ct = default)
    {
        NutricionistaConsultado = id;
        ct.ThrowIfCancellationRequested();
        return Resultado(Detalle);
    }

    public async Task ActualizarNutricionistaAsync(Guid nutricionistaId, NutricionistaEdicionFormulario formulario, CancellationToken ct = default)
    {
        Actualizaciones++;
        NutricionistaActualizado = (nutricionistaId, formulario);
        if (PausaAlActualizar is not null) { await PausaAlActualizar.Task; }
        if (ErrorDeConexionAlActualizar is not null) { throw ErrorDeConexionAlActualizar; }
        await Resultado(ErrorAlActualizar);
    }

    public async Task ActualizarPacienteAsync(Guid pacienteId, PacienteEdicionFormulario formulario, CancellationToken ct = default)
    {
        Actualizaciones++;
        PacienteActualizado = (pacienteId, formulario);
        if (PausaAlActualizar is not null) { await PausaAlActualizar.Task; }
        if (ErrorDeConexionAlActualizar is not null) { throw ErrorDeConexionAlActualizar; }
        await Resultado(ErrorAlActualizar);
    }

    public Task AutorizarDietaAsync(Guid nutricionistaId, Guid dietaId, CancellationToken ct = default) { UltimaAutorizacion = (nutricionistaId, dietaId); return Resultado(); }
    public Task RevocarDietaAsync(Guid nutricionistaId, Guid dietaId, CancellationToken ct = default) { UltimaRevocacion = (nutricionistaId, dietaId); return Resultado(); }
    public Task AsignarRolJefeAsync(Guid nutricionistaId, CancellationToken ct = default) { UltimoJefe = nutricionistaId; return Resultado(); }
    public Task RetirarRolJefeAsync(Guid nutricionistaId, CancellationToken ct = default)
    {
        RetirosDeJefatura++;
        return RetirarRolJefePausadoAsync(nutricionistaId);
    }

    private async Task RetirarRolJefePausadoAsync(Guid nutricionistaId)
    {
        if (PausaAlRetirarJefe is not null) { await PausaAlRetirarJefe.Task; }
        await Resultado(ErrorAlRetirarJefe);
        UltimoJefeRetirado = nutricionistaId;
        Detalle = Detalle with { EsJefe = false };
        Nutricionistas = [.. Nutricionistas.Select(n => n.Id == nutricionistaId ? n with { EsJefe = false } : n)];
    }
    // Si se asigna, el listado de salas espera a que se complete: sirve para ver el estado de carga.
    public TaskCompletionSource? PausaAlListarSalas { get; set; }

    public async Task<IReadOnlyList<Sala>> ListarSalasAsync(CancellationToken ct = default)
    {
        if (PausaAlListarSalas is not null)
        {
            await PausaAlListarSalas.Task;
        }

        if (ErrorDeConexion is not null)
        {
            throw ErrorDeConexion;
        }

        return await Resultado(ErrorAlListarSalas ?? Error, (IReadOnlyList<Sala>)[.. Salas]);
    }
    public Task<int> ContarPacientesEnSalaAsync(Guid salaId, CancellationToken ct = default) => Resultado(PacientesPorSala.GetValueOrDefault(salaId));
    public Task<Guid> CrearSalaAsync(SalaFormulario formulario, CancellationToken ct = default) { SalaCreada = formulario.Nombre; return Resultado(ErrorAlGuardarSala, Guid.NewGuid()); }
    public Task ActualizarSalaAsync(Guid salaId, SalaFormulario formulario, CancellationToken ct = default) { SalaActualizada = (salaId, formulario.Nombre); return Resultado(ErrorAlGuardarSala); }
    public Task EliminarSalaAsync(Guid salaId, CancellationToken ct = default) { SalaEliminada = salaId; return Resultado(ErrorAlEliminarSala); }

    public async Task<Guid> RegistrarNutricionistaAsync(NutricionistaNuevoFormulario formulario, CancellationToken ct = default)
    {
        Registros++;
        NutricionistaRegistrado = formulario;
        if (PausaAlRegistrar is not null)
        {
            await PausaAlRegistrar.Task;
        }

        if (ErrorDeConexionAlRegistrar is not null)
        {
            throw ErrorDeConexionAlRegistrar;
        }

        return await Resultado(ErrorAlRegistrar, NutricionistaCreadoId);
    }

    public async Task<Guid> RegistrarPacienteAsync(PacienteNuevoFormulario formulario, CancellationToken ct = default)
    {
        Registros++;
        PacienteRegistrado = formulario;
        if (PausaAlRegistrar is not null)
        {
            await PausaAlRegistrar.Task;
        }

        if (ErrorDeConexionAlRegistrar is not null)
        {
            throw ErrorDeConexionAlRegistrar;
        }

        return await Resultado(ErrorAlRegistrar, PacienteCreadoId);
    }

    private async Task<T> Resultado<T>(T valor) { await Task.Yield(); if (Error is not null) { throw Error; } return valor; }
    private async Task Resultado() { await Task.Yield(); if (Error is not null) { throw Error; } }
    private static async Task<T> Resultado<T>(ApiException? error, T valor) { await Task.Yield(); if (error is not null) { throw error; } return valor; }
    private static async Task Resultado(ApiException? error) { await Task.Yield(); if (error is not null) { throw error; } }
}
