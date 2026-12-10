using Menus.Client.Inicio;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Inicio;

/// <summary>Falso de <see cref="IPendientesApi"/> para las pruebas de la cola de pendientes (#512).</summary>
internal sealed class PendientesApiFalsa : IPendientesApi
{
    /// <summary>Lo que devuelve la API; por defecto, una cola vacía.</summary>
    public PendientesDeInicio Resultado { get; set; } = new(0, []);

    /// <summary>Si se indica, se lanza al pedir la cola: un error de la API o uno de conexión.</summary>
    public Exception? Error { get; set; }

    /// <summary>Si se indica, la llamada espera a que se complete antes de responder.</summary>
    public TaskCompletionSource? Pausa { get; set; }

    /// <summary>Cuántas veces se pidió la cola.</summary>
    public int Llamadas { get; private set; }

    public async Task<PendientesDeInicio> PendientesAsync(CancellationToken ct = default)
    {
        Llamadas++;
        if (Pausa is not null)
        {
            await Pausa.Task;
        }

        await Task.Yield();
        return Error is null ? Resultado : throw Error;
    }
}

/// <summary>Almacén en memoria de los pendientes ya vistos; separa lo de cada usuario.</summary>
internal sealed class AlmacenDeVistosFalso(params string[] vistos) : IAlmacenDeVistos
{
    /// <summary>El usuario de las pruebas que no necesitan distinguir usuarios.</summary>
    public const string Usuario = "u1";

    private readonly Dictionary<string, HashSet<string>> _porUsuario = new() { [Usuario] = [.. vistos] };

    /// <summary>Lo que hay guardado del usuario por defecto.</summary>
    public HashSet<string> Guardado => De(Usuario);

    /// <summary>Cuántas veces se guardó.</summary>
    public int Guardados { get; private set; }

    /// <summary>Lo que hay guardado de un usuario.</summary>
    public HashSet<string> De(string usuario)
        => _porUsuario.TryGetValue(usuario, out var suyos) ? suyos : _porUsuario[usuario] = [];

    public Task<IReadOnlySet<string>> LeerAsync(string usuario)
        => Task.FromResult<IReadOnlySet<string>>(De(usuario).ToHashSet());

    public Task GuardarAsync(string usuario, IReadOnlyCollection<string> vistos)
    {
        _porUsuario[usuario] = [.. vistos];
        Guardados++;
        return Task.CompletedTask;
    }
}

/// <summary>Registra la cola de pendientes con falsos, para las pruebas que renderizan la barra superior o el inicio.</summary>
internal static class ServiciosDePendientes
{
    /// <summary>Registra una cola de pendientes vacía y un almacén en memoria.</summary>
    /// <param name="servicios">Servicios de la prueba.</param>
    public static void Registrar(IServiceCollection servicios)
    {
        servicios.AddSingleton<IPendientesApi>(new PendientesApiFalsa());
        servicios.AddSingleton<IAlmacenDeVistos>(new AlmacenDeVistosFalso());
        servicios.AddScoped<ColaDePendientes>();
    }
}
