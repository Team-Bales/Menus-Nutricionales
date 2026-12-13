using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Menus.Infrastructure.Mongo;

/// <summary>
/// Al arrancar la API, deja la colección de fichas con su validador y el índice único de RM-08
/// (<see cref="MenusMongoContext.InicializarAsync"/>). Solo se registra si hay MongoDB configurado (#283).
/// </summary>
/// <remarks>
/// <para>
/// Hasta el #283 nadie lo llamaba fuera de las pruebas: en una base nueva, la colección se creaba sin validador ni
/// índice con la primera escritura. Ahora que la API escribe fichas, el índice único es lo que impide dos fichas para
/// el mismo ítem.
/// </para>
/// <para>
/// Corre en segundo plano para no demorar el arranque si MongoDB tarda en responder. Si MongoDB no está listo, reintenta
/// sin reiniciar la API. Un fallo definitivo o la cancelación al apagar se registran sin detener la API: la
/// inicialización es idempotente.
/// </para>
/// </remarks>
public sealed class InicializacionDeFichasHostedService : BackgroundService
{
    private readonly Func<CancellationToken, Task> _inicializar;
    private readonly ILogger<InicializacionDeFichasHostedService> _logger;
    private readonly int _maxIntentos;
    private readonly TimeSpan _retraso;

    /// <param name="contexto">El contexto de MongoDB.</param>
    /// <param name="logger">El registro del resultado.</param>
    public InicializacionDeFichasHostedService(
        MenusMongoContext contexto,
        ILogger<InicializacionDeFichasHostedService> logger)
        : this(ct => contexto.InicializarAsync(ct), logger, maxIntentos: 5, retraso: TimeSpan.FromSeconds(2))
    {
    }

    internal InicializacionDeFichasHostedService(
        Func<CancellationToken, Task> inicializar,
        ILogger<InicializacionDeFichasHostedService> logger,
        int maxIntentos = 5,
        TimeSpan? retraso = null)
    {
        _inicializar = inicializar;
        _logger = logger;
        _maxIntentos = Math.Max(1, maxIntentos);
        _retraso = retraso ?? TimeSpan.FromSeconds(2);
    }

    /// <inheritdoc />
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => InicializarAsync(stoppingToken);

    /// <summary>
    /// Inicializa la colección y registra el resultado; nunca lanza. Está aparte de <see cref="ExecuteAsync"/> para
    /// probarlo sin depender de cuándo arranca <see cref="BackgroundService"/> su tarea (desde .NET 10, en otra).
    /// </summary>
    /// <param name="stoppingToken">Se cancela cuando la API se detiene.</param>
    /// <returns>Una tarea que termina cuando la inicialización terminó, falló definitivamente o se canceló.</returns>
    internal async Task InicializarAsync(CancellationToken stoppingToken)
    {
        for (var intento = 1; intento <= _maxIntentos; intento++)
        {
            try
            {
                stoppingToken.ThrowIfCancellationRequested();
                await _inicializar(stoppingToken);
                _logger.LogInformation("Colección de fichas nutricionales lista, con su validador y su índice único.");
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // La API se detuvo antes de terminar: no hay nada que registrar.
                return;
            }
            catch (Exception ex)
            {
                var quedanIntentos = intento < _maxIntentos;
                _logger.LogWarning(
                    "No se pudo inicializar la colección de fichas nutricionales en el intento {Intento}/{MaxIntentos} ({Tipo}){Accion}.",
                    intento,
                    _maxIntentos,
                    ex.GetType().FullName,
                    quedanIntentos ? "; se reintentará" : "; no se pudo inicializar");

                if (!quedanIntentos)
                {
                    return;
                }

                try
                {
                    await Task.Delay(_retraso, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }
}
