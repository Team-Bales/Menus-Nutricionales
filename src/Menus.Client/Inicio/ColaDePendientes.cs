using Menus.Client.Services;

namespace Menus.Client.Inicio;

/// <summary>
/// Estado compartido de la cola de pendientes (#512): lo usan la insignia de la barra superior y el panel del inicio,
/// así piden la cola una vez y se mantienen de acuerdo en cuántos quedan por ver.
/// </summary>
public sealed class ColaDePendientes(IPendientesApi api, IAlmacenDeVistos almacen)
{
    private HashSet<string> _vistos = [];
    private Task? _cargaEnCurso;
    private string _usuario = string.Empty;

    /// <summary>Se dispara cuando cambia la cola o lo visto, para que los componentes se repinten.</summary>
    public event Action? Cambio;

    /// <summary>La cola tal como llegó de la API.</summary>
    public PendientesDeInicio Datos { get; private set; } = new(0, []);

    /// <summary>Mensaje del último fallo al cargar, o nulo si salió bien.</summary>
    public string? Error { get; private set; }

    /// <summary>Si ya terminó la primera carga (con o sin error).</summary>
    public bool Cargada { get; private set; }

    /// <summary>
    /// Pendientes sin ver entre los de la lista. Los que no caben en ella no cuentan: no se podrían marcar y la cuenta
    /// nunca llegaría a cero. Cuántos hay en total lo dice <see cref="Datos"/>.
    /// </summary>
    public int NoVistos => Datos.Elementos.Count(e => !EstaVisto(e));

    /// <summary>Si el pendiente ya se vio.</summary>
    /// <param name="pendiente">El pendiente.</param>
    public bool EstaVisto(Pendiente pendiente) => _vistos.Contains(pendiente.Clave);

    /// <summary>
    /// Pide la cola de un usuario y recuerda lo que ya vio. Si ya hay una carga en curso para él, espera a esa en vez
    /// de pedirla otra vez.
    /// </summary>
    /// <param name="usuario">Identificador del usuario de la sesión.</param>
    public async Task CargarAsync(string usuario)
    {
        if (usuario != _usuario)
        {
            Olvidar(usuario);
        }

        var carga = _cargaEnCurso ??= CargarInternoAsync(usuario);
        try
        {
            await carga;
        }
        finally
        {
            if (_cargaEnCurso == carga)
            {
                _cargaEnCurso = null;
            }
        }
    }

    /// <summary>Marca un pendiente como visto y lo recuerda.</summary>
    /// <param name="pendiente">El pendiente que se abrió.</param>
    public async Task MarcarVistoAsync(Pendiente pendiente)
    {
        if (!_vistos.Add(pendiente.Clave))
        {
            return;
        }

        await GuardarAsync();
    }

    /// <summary>Marca todos los pendientes de la lista como vistos.</summary>
    public async Task MarcarTodosAsync()
    {
        _vistos.UnionWith(Datos.Elementos.Select(e => e.Clave));
        await GuardarAsync();
    }

    /// <summary>
    /// Borra lo del usuario anterior antes de pedir nada: el servicio vive mientras la pestaña esté abierta, y quien
    /// entra después no debe ver, ni un instante, los pacientes que atendía otro.
    /// </summary>
    private void Olvidar(string usuario)
    {
        _usuario = usuario;
        _vistos = [];
        _cargaEnCurso = null;
        Datos = new(0, []);
        Error = null;
        Cargada = false;
        Cambio?.Invoke();
    }

    private async Task CargarInternoAsync(string usuario)
    {
        var vistos = new HashSet<string>();
        var datos = new PendientesDeInicio(0, []);
        string? error = null;
        try
        {
            vistos = [.. await almacen.LeerAsync(usuario)];
            datos = await api.PendientesAsync();
            // Lo que ya no está pendiente se olvida, para que lo guardado no crezca sin límite.
            vistos.IntersectWith(datos.Elementos.Select(e => e.Clave));
        }
        catch (ApiException ex)
        {
            error = ex.Message;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            error = MensajesDeConexion.SinServidor;
        }

        // Si mientras tanto entró otro usuario, esta respuesta ya no es de nadie.
        if (usuario != _usuario)
        {
            return;
        }

        _vistos = vistos;
        Datos = datos;
        Error = error;
        Cargada = true;
        Cambio?.Invoke();
    }

    private async Task GuardarAsync()
    {
        await almacen.GuardarAsync(_usuario, _vistos);
        Cambio?.Invoke();
    }
}
