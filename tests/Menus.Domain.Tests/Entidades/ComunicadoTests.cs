using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;

namespace Menus.Domain.Tests.Entidades;

/// <summary>Pruebas de <see cref="Comunicado"/>, la prensa interna (#513).</summary>
public sealed class ComunicadoTests
{
    private static readonly DateTime Ahora = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
    private readonly Guid _admin = Guid.NewGuid();

    private Comunicado Nuevo(DestinatarioDeComunicado destinatario = DestinatarioDeComunicado.Todos)
        => new(Guid.NewGuid(), "Cambio de horario", "El comedor abre a las 8.", destinatario, _admin, Ahora);

    [Fact]
    public void Al_publicarse_guarda_sus_datos_recortados_y_queda_vigente()
    {
        var comunicado = new Comunicado(
            Guid.NewGuid(), "  Aviso  ", "  Texto del aviso. \n", DestinatarioDeComunicado.Personal, _admin, Ahora);

        Assert.Equal("Aviso", comunicado.Titulo);
        Assert.Equal("Texto del aviso.", comunicado.Texto);
        Assert.Equal(DestinatarioDeComunicado.Personal, comunicado.Destinatario);
        Assert.Equal(_admin, comunicado.PublicadoPor);
        Assert.Equal(Ahora, comunicado.FechaPublicacion);
        Assert.Null(comunicado.FechaRetiro);
        Assert.True(comunicado.EstaVigente);
    }

    [Theory]
    [InlineData(null, "Texto")]
    [InlineData("   ", "Texto")]
    [InlineData("Título", null)]
    [InlineData("Título", "  ")]
    public void El_titulo_y_el_texto_son_obligatorios(string? titulo, string? texto)
        => Assert.Throws<DatoInvalidoException>(
            () => new Comunicado(Guid.NewGuid(), titulo!, texto!, DestinatarioDeComunicado.Todos, _admin, Ahora));

    [Fact]
    public void El_titulo_y_el_texto_tienen_longitud_maxima()
    {
        var titulo = new string('a', Comunicado.TituloMaximo);
        var texto = new string('b', Comunicado.TextoMaximo);

        var justo = new Comunicado(Guid.NewGuid(), titulo, texto, DestinatarioDeComunicado.Todos, _admin, Ahora);

        Assert.Equal(titulo, justo.Titulo);
        Assert.Throws<DatoInvalidoException>(() => justo.Editar(titulo + "a", texto, DestinatarioDeComunicado.Todos));
        Assert.Throws<DatoInvalidoException>(() => justo.Editar(titulo, texto + "b", DestinatarioDeComunicado.Todos));
    }

    [Fact]
    public void El_error_dice_que_campo_falla_con_un_mensaje_en_espanol()
    {
        var largo = Assert.Throws<DatoInvalidoException>(() => Nuevo().Editar(
            new string('a', Comunicado.TituloMaximo + 1), "X", DestinatarioDeComunicado.Todos));

        Assert.Equal("titulo", largo.Campo);
        Assert.Equal("El título no puede exceder 120 caracteres.", largo.Message);
    }

    [Fact]
    public void Un_destinatario_fuera_de_la_lista_no_se_acepta()
        => Assert.Throws<DatoInvalidoException>(() => Nuevo((DestinatarioDeComunicado)99));

    [Fact]
    public void La_fecha_de_publicacion_tiene_que_ser_utc()
        => Assert.Throws<DatoInvalidoException>(() => new Comunicado(
            Guid.NewGuid(), "T", "X", DestinatarioDeComunicado.Todos, _admin, DateTime.SpecifyKind(Ahora, DateTimeKind.Local)));

    [Fact]
    public void Editar_cambia_titulo_texto_y_destinatario_sin_tocar_quien_ni_cuando()
    {
        var comunicado = Nuevo();

        comunicado.Editar(" Nuevo título ", "Nuevo texto", DestinatarioDeComunicado.Pacientes);

        Assert.Equal("Nuevo título", comunicado.Titulo);
        Assert.Equal("Nuevo texto", comunicado.Texto);
        Assert.Equal(DestinatarioDeComunicado.Pacientes, comunicado.Destinatario);
        Assert.Equal(Ahora, comunicado.FechaPublicacion);
        Assert.Equal(_admin, comunicado.PublicadoPor);
    }

    [Fact]
    public void Retirar_deja_la_fecha_y_deja_de_estar_vigente()
    {
        var comunicado = Nuevo();

        comunicado.Retirar(Ahora.AddDays(1));

        Assert.False(comunicado.EstaVigente);
        Assert.Equal(Ahora.AddDays(1), comunicado.FechaRetiro);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void La_fecha_de_retiro_tiene_que_ser_utc(DateTimeKind clase)
    {
        var comunicado = Nuevo();

        var error = Assert.Throws<DatoInvalidoException>(() => comunicado.Retirar(DateTime.SpecifyKind(Ahora, clase)));

        Assert.Equal("fecha", error.Campo);
        Assert.True(comunicado.EstaVigente);
    }

    [Fact]
    public void Un_comunicado_retirado_no_se_edita_ni_se_retira_otra_vez()
    {
        var comunicado = Nuevo();
        comunicado.Retirar(Ahora);

        Assert.Throws<ReglaDeNegocioException>(() => comunicado.Editar("T", "X", DestinatarioDeComunicado.Todos));
        Assert.Throws<ReglaDeNegocioException>(() => comunicado.Retirar(Ahora.AddDays(1)));
        Assert.Equal(Ahora, comunicado.FechaRetiro);
    }

    [Theory]
    [InlineData(DestinatarioDeComunicado.Todos, "Admin", true)]
    [InlineData(DestinatarioDeComunicado.Todos, "Nutricionista", true)]
    [InlineData(DestinatarioDeComunicado.Todos, "Paciente", true)]
    [InlineData(DestinatarioDeComunicado.Personal, "Admin", true)]
    [InlineData(DestinatarioDeComunicado.Personal, "Nutricionista", true)]
    [InlineData(DestinatarioDeComunicado.Personal, "Paciente", false)]
    [InlineData(DestinatarioDeComunicado.Pacientes, "Paciente", true)]
    [InlineData(DestinatarioDeComunicado.Pacientes, "Nutricionista", false)]
    [InlineData(DestinatarioDeComunicado.Pacientes, "Admin", false)]
    [InlineData(DestinatarioDeComunicado.Todos, "Visitante", false)]
    public void Cada_rol_ve_solo_lo_dirigido_a_el(DestinatarioDeComunicado destinatario, string rol, bool visible)
        => Assert.Equal(visible, Comunicado.DestinatariosDe(rol).Contains(destinatario));
}
