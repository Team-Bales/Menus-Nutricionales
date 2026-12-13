using System.Net;
using Menus.Client.Inicio;
using Menus.Client.Services;

namespace Menus.Client.Tests.Inicio;

/// <summary>Pruebas del estado compartido de la cola de pendientes (#512).</summary>
public sealed class ColaDePendientesTests
{
    private static Pendiente Nuevo(string tipo = "revalorizacion") => new(tipo, Guid.NewGuid(), null, "Titulo", null, DateTime.UtcNow);

    private static PendientesDeInicio Cola(params Pendiente[] elementos) => new(elementos.Length, elementos);

    [Fact]
    public async Task Al_cargar_deja_los_pendientes_y_cuenta_los_no_vistos()
    {
        var uno = Nuevo();
        var dos = Nuevo();
        var api = new PendientesApiFalsa { Resultado = Cola(uno, dos) };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso(uno.Clave));

        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        Assert.True(cola.Cargada);
        Assert.Equal(2, cola.Datos.Elementos.Count);
        Assert.True(cola.EstaVisto(uno));
        Assert.False(cola.EstaVisto(dos));
        Assert.Equal(1, cola.NoVistos);
        Assert.Null(cola.Error);
    }

    [Fact]
    public async Task Con_la_lista_recortada_se_puede_dejar_la_cuenta_en_cero()
    {
        // La API trae como mucho 50: lo que no llega no se puede marcar, así que no cuenta como sin ver.
        var api = new PendientesApiFalsa { Resultado = new PendientesDeInicio(53, [Nuevo(), Nuevo()]) };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);
        Assert.Equal(2, cola.NoVistos);

        await cola.MarcarTodosAsync();

        Assert.Equal(0, cola.NoVistos);
        Assert.Equal(53, cola.Datos.Total);
    }

    [Fact]
    public async Task Marcar_un_pendiente_como_visto_lo_guarda_y_avisa_del_cambio()
    {
        var uno = Nuevo();
        var almacen = new AlmacenDeVistosFalso();
        var cola = new ColaDePendientes(new PendientesApiFalsa { Resultado = Cola(uno) }, almacen);
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);
        var avisos = 0;
        cola.Cambio += () => avisos++;

        await cola.MarcarVistoAsync(uno);

        Assert.True(cola.EstaVisto(uno));
        Assert.Equal(0, cola.NoVistos);
        Assert.Equal([uno.Clave], almacen.Guardado);
        Assert.Equal(1, avisos);
    }

    [Fact]
    public async Task Marcar_otra_vez_lo_ya_visto_no_vuelve_a_guardar()
    {
        var uno = Nuevo();
        var almacen = new AlmacenDeVistosFalso(uno.Clave);
        var cola = new ColaDePendientes(new PendientesApiFalsa { Resultado = Cola(uno) }, almacen);
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        await cola.MarcarVistoAsync(uno);

        Assert.Equal(0, almacen.Guardados);
    }

    [Fact]
    public async Task Marcar_todos_deja_cero_no_vistos()
    {
        var almacen = new AlmacenDeVistosFalso();
        var elementos = new[] { Nuevo(), Nuevo(), Nuevo() };
        var cola = new ColaDePendientes(new PendientesApiFalsa { Resultado = Cola(elementos) }, almacen);
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        await cola.MarcarTodosAsync();

        Assert.Equal(0, cola.NoVistos);
        Assert.Equal(elementos.Select(e => e.Clave).Order(), almacen.Guardado.Order());
    }

    [Fact]
    public async Task Al_cargar_olvida_los_vistos_que_ya_no_estan_pendientes()
    {
        var vigente = Nuevo();
        var almacen = new AlmacenDeVistosFalso(vigente.Clave, "revalorizacion:viejo");
        var cola = new ColaDePendientes(new PendientesApiFalsa { Resultado = Cola(vigente) }, almacen);

        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);
        await cola.MarcarTodosAsync();

        Assert.Equal([vigente.Clave], almacen.Guardado);
    }

    [Fact]
    public async Task Cargar_de_nuevo_recoge_los_cambios_y_conserva_los_vistos()
    {
        var uno = Nuevo();
        var dos = Nuevo();
        var api = new PendientesApiFalsa { Resultado = Cola(uno) };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);
        await cola.MarcarVistoAsync(uno);

        api.Resultado = Cola(uno, dos);
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        Assert.Equal(1, cola.NoVistos);
        Assert.True(cola.EstaVisto(uno));
    }

    [Fact]
    public async Task Dos_cargas_a_la_vez_piden_la_cola_una_sola_vez()
    {
        var pausa = new TaskCompletionSource();
        var api = new PendientesApiFalsa { Resultado = Cola(Nuevo()), Pausa = pausa };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());

        var primera = cola.CargarAsync(AlmacenDeVistosFalso.Usuario);
        var segunda = cola.CargarAsync(AlmacenDeVistosFalso.Usuario);
        pausa.SetResult();
        await Task.WhenAll(primera, segunda);

        Assert.Equal(1, api.Llamadas);
    }

    [Fact]
    public async Task Un_error_de_la_api_deja_el_mensaje_y_la_cola_vacia()
    {
        var api = new PendientesApiFalsa { Error = new ApiException(HttpStatusCode.InternalServerError, "Fallo.") };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());

        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        Assert.Equal("Fallo.", cola.Error);
        Assert.Empty(cola.Datos.Elementos);
        Assert.Equal(0, cola.NoVistos);
        Assert.True(cola.Cargada);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_fallo_de_conexion_deja_el_mensaje_de_conexion(bool esSinConexion)
    {
        var api = new PendientesApiFalsa { Error = esSinConexion ? new HttpRequestException() : new TaskCanceledException() };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());

        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        Assert.Equal(MensajesDeConexion.SinServidor, cola.Error);
    }

    [Fact]
    public async Task Una_carga_correcta_borra_el_error_anterior()
    {
        var api = new PendientesApiFalsa { Error = new ApiException(HttpStatusCode.InternalServerError, "Fallo.") };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        api.Error = null;
        await cola.CargarAsync(AlmacenDeVistosFalso.Usuario);

        Assert.Null(cola.Error);
    }

    [Fact]
    public async Task Otro_usuario_no_ve_la_cola_del_anterior_mientras_carga_la_suya()
    {
        var api = new PendientesApiFalsa { Resultado = Cola(Nuevo()) };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());
        await cola.CargarAsync("u1");

        api.Pausa = new TaskCompletionSource();
        var carga = cola.CargarAsync("u2");

        Assert.Empty(cola.Datos.Elementos);
        Assert.Equal(0, cola.NoVistos);
        Assert.False(cola.Cargada);
        api.Pausa.SetResult();
        await carga;
        Assert.True(cola.Cargada);
    }

    [Fact]
    public async Task La_respuesta_tardia_del_usuario_anterior_se_descarta()
    {
        var delPrimero = Nuevo();
        var delSegundo = Nuevo();
        var pausaDelPrimero = new TaskCompletionSource();
        var api = new PendientesApiFalsa { Resultado = Cola(delPrimero), Pausa = pausaDelPrimero };
        var cola = new ColaDePendientes(api, new AlmacenDeVistosFalso());
        var primera = cola.CargarAsync("u1");

        api.Pausa = null;
        api.Resultado = Cola(delSegundo);
        await cola.CargarAsync("u2");
        api.Resultado = Cola(delPrimero);
        pausaDelPrimero.SetResult();
        await primera;

        Assert.Equal([delSegundo], cola.Datos.Elementos);
        Assert.Equal(2, api.Llamadas);
    }

    [Fact]
    public async Task Lo_visto_por_un_usuario_no_afecta_a_otro()
    {
        var compartido = Nuevo();
        var almacen = new AlmacenDeVistosFalso();
        var cola = new ColaDePendientes(new PendientesApiFalsa { Resultado = Cola(compartido) }, almacen);
        await cola.CargarAsync("u1");
        await cola.MarcarVistoAsync(compartido);

        await cola.CargarAsync("u2");

        Assert.Equal(1, cola.NoVistos);
        await cola.MarcarTodosAsync();
        Assert.Equal([compartido.Clave], almacen.De("u1"));
        Assert.Equal([compartido.Clave], almacen.De("u2"));
    }

    [Theory]
    [InlineData("revalorizacion", "revalorizaciones")]
    [InlineData("valoracion-propia", "mi-atencion")]
    [InlineData("otro-tipo", "")]
    public void Cada_tipo_lleva_a_su_pantalla(string tipo, string ruta)
        => Assert.Equal(ruta, new Pendiente(tipo, Guid.NewGuid(), null, "T", null, DateTime.UtcNow).Ruta);

    [Fact]
    public void Un_menu_por_dictaminar_lleva_a_su_revision_y_una_valoracion_de_paciente_a_su_ficha()
    {
        var menu = Guid.NewGuid();
        var paciente = Guid.NewGuid();

        Assert.Equal($"menus/{menu}/revision", new Pendiente("menu-por-dictaminar", menu, null, "T", null, DateTime.UtcNow).Ruta);
        Assert.Equal($"admin/pacientes/{paciente}", new Pendiente("valoracion-de-paciente", Guid.NewGuid(), paciente, "T", null, DateTime.UtcNow).Ruta);
    }

    [Fact]
    public void Los_pendientes_del_admin_llevan_a_la_pantalla_donde_se_resuelven()
    {
        var id = Guid.NewGuid();
        Assert.Equal($"admin/pacientes/{id}", new Pendiente("paciente-sin-dieta", id, null, "T", null, DateTime.UtcNow).Ruta);
        Assert.Equal($"admin/nutricionistas/{id}", new Pendiente("nutricionista-sin-dietas", id, null, "T", null, DateTime.UtcNow).Ruta);
        Assert.Equal($"catalogo/dietas/{id}", new Pendiente("dieta-sin-menus", id, null, "T", null, DateTime.UtcNow).Ruta);
    }

    [Theory]
    [InlineData("paciente-sin-dieta", "Inscribir")]
    [InlineData("nutricionista-sin-dietas", null)]
    [InlineData("dieta-sin-menus", null)]
    [InlineData("revalorizacion", null)]
    [InlineData("menu-por-dictaminar", null)]
    public void Solo_el_paciente_sin_dieta_tiene_una_accion_directa(string tipo, string? accion)
        => Assert.Equal(accion, new Pendiente(tipo, Guid.NewGuid(), null, "T", null, DateTime.UtcNow).Accion);

    [Theory]
    [InlineData("paciente-sin-dieta", false)]
    [InlineData("nutricionista-sin-dietas", false)]
    [InlineData("dieta-sin-menus", false)]
    [InlineData("revalorizacion", true)]
    [InlineData("menu-por-dictaminar", true)]
    public void Los_pendientes_del_admin_no_tienen_fecha_propia(string tipo, bool tieneFecha)
        => Assert.Equal(tieneFecha, new Pendiente(tipo, Guid.NewGuid(), null, "T", null, DateTime.UtcNow).TieneFecha);
}
