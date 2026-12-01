using Menus.Client.Services;
using Menus.Client.Valoraciones;

namespace Menus.Client.Tests.Pages;

/// <summary>Falso de <see cref="IRevalorizacionesApi"/> para las pruebas bUnit de las revalorizaciones (#392).</summary>
internal sealed class RevalorizacionesApiFalsa : IRevalorizacionesApi
{
    public List<RevalorizacionPendiente> Pendientes { get; set; } = [];

    /// <summary>Errores que lanzan las operaciones: una <see cref="ApiException"/> o un fallo de conexión.</summary>
    public Exception? ErrorAlListar { get; set; }
    public Exception? ErrorAlRegistrar { get; set; }
    public TaskCompletionSource? PausaAlRegistrar { get; set; }
    public TaskCompletionSource? PausaAlListar { get; set; }

    public Guid? NutricionistaConsultado { get; private set; }
    public int Registros { get; private set; }
    public (Guid Revalorizacion, Guid Resultado)? UltimoRegistro { get; private set; }

    public static RevalorizacionPendiente Nueva(Guid revisada, DateTime solicitud)
        => new(Guid.NewGuid(), solicitud, AdministracionApiFalsa.NutricionistaId, revisada, null);

    public async Task<IReadOnlyList<RevalorizacionPendiente>> ListarPendientesAsync(Guid nutricionistaId, CancellationToken ct = default)
    {
        NutricionistaConsultado = nutricionistaId;
        if (PausaAlListar is not null)
        {
            await PausaAlListar.Task;
        }

        await Task.Yield();
        if (ErrorAlListar is not null)
        {
            throw ErrorAlListar;
        }

        return [.. Pendientes];
    }

    public async Task<Guid> RegistrarResultadoAsync(Guid revalorizacionId, Guid resultadoNutricionalId, CancellationToken ct = default)
    {
        Registros++;
        if (PausaAlRegistrar is not null)
        {
            await PausaAlRegistrar.Task;
        }

        await Task.Yield();
        if (ErrorAlRegistrar is not null)
        {
            throw ErrorAlRegistrar;
        }

        UltimoRegistro = (revalorizacionId, resultadoNutricionalId);
        Pendientes.RemoveAll(p => p.Id == revalorizacionId);
        return Guid.NewGuid();
    }
}
