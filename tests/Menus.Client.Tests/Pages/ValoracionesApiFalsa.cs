using Menus.Client.Services;
using Menus.Client.Valoraciones;

namespace Menus.Client.Tests.Pages;

/// <summary>Falso de <see cref="IValoracionesApi"/> para las pruebas bUnit de las valoraciones (#391).</summary>
internal sealed class ValoracionesApiFalsa : IValoracionesApi
{
    public static readonly ResultadoNutricional Buena = new(Guid.Parse("c0cf2cb9-45bb-4a30-ab00-0c6a8bfc5ca1"), "Buena", 4);
    public static readonly ResultadoNutricional Mala = new(Guid.Parse("4077627e-08b1-404a-aeb5-bb64a90538ba"), "Mala", 2);

    public List<ResultadoNutricional> Resultados { get; set; } = [Mala, Buena];
    public List<Valoracion> DelPaciente { get; set; } = [];
    public List<Valoracion> DeLaDieta { get; set; } = [];

    /// <summary>Errores que lanzan las operaciones: una <see cref="ApiException"/> o un fallo de conexión.</summary>
    public Exception? ErrorAlListar { get; set; }
    public Exception? ErrorAlRegistrar { get; set; }
    public TaskCompletionSource? PausaAlRegistrar { get; set; }

    /// <summary>Si está, cada consulta de una valoración espera a que se complete.</summary>
    public TaskCompletionSource? PausaAlObtener { get; set; }

    /// <summary>Consultas de una valoración que ya empezaron, terminadas o no.</summary>
    public int ObtencionesIniciadas { get; private set; }

    public int ResultadosPedidos { get; private set; }
    public int ListadosDelPaciente { get; private set; }
    public int Registros { get; private set; }
    public (Guid MenuId, Guid PacienteId, Guid ResultadoId)? UltimoRegistro { get; private set; }

    /// <summary>Una valoración como la devuelve la API.</summary>
    public static Valoracion Nueva(Guid menuId, DateTime fecha, ResultadoNutricional? resultado = null, string nutricionista = "Lucía Pérez")
        => new(Guid.NewGuid(), menuId, AdministracionApiFalsa.PacienteId, Guid.NewGuid(), resultado ?? Buena, fecha,
            nutricionista, "Yudivián Almeida");

    public Task<IReadOnlyList<ResultadoNutricional>> ListarResultadosAsync(CancellationToken ct = default)
    {
        ResultadosPedidos++;
        return Resultado<IReadOnlyList<ResultadoNutricional>>(ErrorAlListar, [.. Resultados]);
    }

    public async Task<Guid> RegistrarAsync(Guid menuId, Guid pacienteId, Guid resultadoNutricionalId, CancellationToken ct = default)
    {
        Registros++;
        if (PausaAlRegistrar is not null)
        {
            await PausaAlRegistrar.Task;
        }

        await Resultado(ErrorAlRegistrar, true);
        UltimoRegistro = (menuId, pacienteId, resultadoNutricionalId);
        var resultado = Resultados.First(r => r.Id == resultadoNutricionalId);
        DelPaciente.Insert(0, Nueva(menuId, DateTime.UtcNow, resultado, "Nutricionista actual"));
        return Guid.NewGuid();
    }

    public Task<IReadOnlyList<Valoracion>> ListarDePacienteAsync(Guid pacienteId, CancellationToken ct = default)
    {
        ListadosDelPaciente++;
        return Resultado<IReadOnlyList<Valoracion>>(ErrorAlListar, [.. DelPaciente]);
    }

    /// <summary>Las valoraciones que devuelve el detalle, por id.</summary>
    public Dictionary<Guid, Valoracion> PorId { get; } = [];

    public async Task<Valoracion> ObtenerAsync(Guid id, CancellationToken ct = default)
    {
        ObtencionesIniciadas++;
        if (PausaAlObtener is not null)
        {
            await PausaAlObtener.Task;
        }

        return await Resultado(ErrorAlListar, PorId[id]);
    }

    public int ListadosDeLaDieta { get; private set; }

    public Task<IReadOnlyList<Valoracion>> ListarDeDietaAsync(Guid dietaId, CancellationToken ct = default)
    {
        ListadosDeLaDieta++;
        return Resultado<IReadOnlyList<Valoracion>>(ErrorAlListar, [.. DeLaDieta]);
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
