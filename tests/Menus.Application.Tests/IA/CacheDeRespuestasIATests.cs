using System.Security.Cryptography;
using System.Text;
using Menus.Application.Comun;
using Menus.Application.IA;
using Menus.Application.IA.Orquestacion;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas de la caché de respuestas de IA (#329, contrato de IA §9) sobre un <see cref="ICache"/> en memoria.
/// </summary>
public sealed class CacheDeRespuestasIATests
{
    private static readonly RespuestaIADto Respuesta = new("Resumen", [], [], [], [], true);

    [Fact]
    public async Task La_primera_busqueda_no_encuentra_nada_y_tras_guardar_devuelve_la_misma_respuesta()
    {
        var cache = Cache(new CacheEspia());
        const string entrada = "bloque valoracion: 34 de 50 ítems";

        Assert.Null(await cache.ObtenerAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, entrada, CancellationToken.None));

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, entrada, Respuesta, CancellationToken.None);

        Assert.Equal(Respuesta, await cache.ObtenerAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, entrada, CancellationToken.None));
    }

    [Fact]
    public async Task La_clave_sigue_el_contrato_ia_9_con_el_modo_la_version_y_el_hash_de_la_entrada()
    {
        var espia = new CacheEspia();
        var cache = Cache(espia);
        const string entrada = "entrada de prueba";

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Determinista, entrada, Respuesta, CancellationToken.None);

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(entrada))).ToLowerInvariant();
        Assert.Equal($"ia:explicaranalisis:determinista:v1:{hash}", espia.Guardados.Single().Clave);
    }

    [Fact]
    public async Task El_modo_llm_y_la_version_de_prompt_forman_parte_de_la_clave()
    {
        var espia = new CacheEspia();
        var opciones = new IAOptions { VersionDePrompt = "v7" };
        var cache = new CacheDeRespuestasIA(espia, Options.Create(opciones), NullLogger<CacheDeRespuestasIA>.Instance);

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", Respuesta, CancellationToken.None);

        Assert.StartsWith("ia:explicaranalisis:llm:v7:", espia.Guardados.Single().Clave);
    }

    [Fact]
    public async Task Los_mismos_datos_dan_la_misma_clave_y_datos_distintos_dan_otra()
    {
        var espia = new CacheEspia();
        var cache = Cache(espia);

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "a", Respuesta, CancellationToken.None);
        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "a", Respuesta, CancellationToken.None);
        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "b", Respuesta, CancellationToken.None);
        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Determinista, "a", Respuesta, CancellationToken.None);

        var claves = espia.Guardados.Select(g => g.Clave).ToList();
        Assert.Equal(claves[0], claves[1]);
        Assert.NotEqual(claves[0], claves[2]);
        Assert.NotEqual(claves[0], claves[3]);
        Assert.Equal(3, claves.Distinct().Count());
    }

    [Fact]
    public async Task La_clave_no_contiene_ningun_guid_ni_el_texto_de_la_entrada()
    {
        var espia = new CacheEspia();
        var cache = Cache(espia);
        var paciente = Guid.NewGuid();
        var entrada = $"Paciente {paciente}: Juan Pérez, 34 años";

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, entrada, Respuesta, CancellationToken.None);

        var clave = espia.Guardados.Single().Clave;
        Assert.DoesNotContain(paciente.ToString(), clave);
        Assert.DoesNotContain("Juan", clave);
        Assert.DoesNotContain("Pérez", clave);
    }

    [Fact]
    public async Task La_respuesta_se_guarda_con_un_tiempo_de_vida_de_24_horas()
    {
        var espia = new CacheEspia();
        var cache = Cache(espia);

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", Respuesta, CancellationToken.None);

        Assert.Equal(TimeSpan.FromHours(24), espia.Guardados.Single().TiempoDeVida);
    }

    [Fact]
    public async Task Si_la_cache_falla_la_busqueda_devuelve_null_y_el_guardado_no_propaga()
    {
        var cache = Cache(new CacheQueFalla());

        Assert.Null(await cache.ObtenerAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", CancellationToken.None));
        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", Respuesta, CancellationToken.None);
    }

    [Fact]
    public async Task Cada_fallo_de_la_cache_se_registra_como_advertencia_sin_la_entrada()
    {
        var logger = new LoggerEspia();
        var cache = new CacheDeRespuestasIA(new CacheQueFalla(), Options.Create(new IAOptions()), logger);
        const string entrada = "Juan Pérez, 34 años, valoración 34 de 50";

        await cache.ObtenerAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, entrada, CancellationToken.None);
        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, entrada, Respuesta, CancellationToken.None);

        var advertencias = logger.Registros.Where(r => r.Nivel == LogLevel.Warning).ToList();
        Assert.Equal(2, advertencias.Count);
        Assert.All(advertencias, r =>
        {
            Assert.DoesNotContain(entrada, r.Mensaje);
            Assert.DoesNotContain("Juan", r.Mensaje);
        });
    }

    private static CacheDeRespuestasIA Cache(ICache cache)
        => new(cache, Options.Create(new IAOptions()), NullLogger<CacheDeRespuestasIA>.Instance);

    /// <summary>Logger que guarda el nivel y el mensaje formateado de cada registro.</summary>
    private sealed class LoggerEspia : ILogger<CacheDeRespuestasIA>
    {
        public List<(LogLevel Nivel, string Mensaje)> Registros { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Registros.Add((logLevel, formatter(state, exception)));
    }

    /// <summary>Caché en memoria que registra las claves y los tiempos de vida con los que se guarda.</summary>
    private sealed class CacheEspia : ICache
    {
        private readonly Dictionary<string, object> _valores = [];

        public List<(string Clave, TimeSpan TiempoDeVida)> Guardados { get; } = [];

        public Task<T?> ObtenerAsync<T>(string clave, CancellationToken ct = default) where T : class
            => Task.FromResult<T?>(_valores.TryGetValue(clave, out var valor) ? (T)valor : null);

        public Task GuardarAsync<T>(string clave, T valor, TimeSpan tiempoDeVida, CancellationToken ct = default) where T : class
        {
            _valores[clave] = valor;
            Guardados.Add((clave, tiempoDeVida));
            return Task.CompletedTask;
        }

        public Task InvalidarAsync(string clave, CancellationToken ct = default)
        {
            _valores.Remove(clave);
            return Task.CompletedTask;
        }
    }

    /// <summary>Caché que lanza siempre, como una Redis caída sin manejar.</summary>
    private sealed class CacheQueFalla : ICache
    {
        public Task<T?> ObtenerAsync<T>(string clave, CancellationToken ct = default) where T : class
            => throw new InvalidOperationException("Redis no responde");

        public Task GuardarAsync<T>(string clave, T valor, TimeSpan tiempoDeVida, CancellationToken ct = default) where T : class
            => throw new InvalidOperationException("Redis no responde");

        public Task InvalidarAsync(string clave, CancellationToken ct = default)
            => throw new InvalidOperationException("Redis no responde");
    }
}
