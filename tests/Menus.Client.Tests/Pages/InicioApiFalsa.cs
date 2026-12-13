using Menus.Client.Inicio;
using Menus.Client.Services;

namespace Menus.Client.Tests.Pages;

/// <summary>Falso de <see cref="IInicioApi"/> para las pruebas bUnit del inicio (#511).</summary>
internal sealed class InicioApiFalsa : IInicioApi
{
    /// <summary>Resumen que se devuelve; por defecto, tres tarjetas de una persona del personal.</summary>
    public ResumenDeInicio Resumen { get; set; } = new(
    [
        new("alimentos", "Alimentos", 1m),
        new("platos", "Platos", 1m),
        new("dietas", "Dietas", 1m),
    ]);

    /// <summary>Si se indica, se lanza al pedir el resumen: un error de la API o uno de conexión.</summary>
    public Exception? Error { get; set; }

    /// <summary>Número de veces que se pidió el resumen.</summary>
    public int Llamadas { get; private set; }

    public async Task<ResumenDeInicio> ResumenAsync(CancellationToken ct = default)
    {
        Llamadas++;
        await Task.Yield();
        return Error is null ? Resumen : throw Error;
    }
}
