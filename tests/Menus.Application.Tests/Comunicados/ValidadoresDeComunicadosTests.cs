using FluentValidation;
using Menus.Application.Comunicados;
using Menus.Domain.Entidades;

namespace Menus.Application.Tests.Comunicados;

/// <summary>Pruebas de la forma de la entrada de comunicados (#513, ADR-010 §3: 422 con los errores por campo).</summary>
public sealed class ValidadoresDeComunicadosTests
{
    private static string[] Campos<T>(AbstractValidator<T> validador, T solicitud)
        => [.. validador.Validate(solicitud).Errors.Select(e => e.PropertyName).Distinct()];

    [Fact]
    public void Publicar_valido_no_tiene_errores()
    {
        var solicitud = new PublicarComunicadoCommand("Aviso de menu", "Hoy hay lasaña.", "Todos");
        Assert.Empty(Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Fact]
    public void Editar_valido_no_tiene_errores()
    {
        var solicitud = new EditarComunicadoCommand(Guid.NewGuid(), "Aviso de menu", "Hoy hay lasaña.", "Personal");
        Assert.Empty(Campos(new EditarComunicadoValidator(), solicitud));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Publicar_sin_titulo_falla_en_Titulo(string titulo)
    {
        var solicitud = new PublicarComunicadoCommand(titulo, "Texto de prueba.", "Todos");
        Assert.Equal(["Titulo"], Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Fact]
    public void Publicar_titulo_nulo_no_lanza_y_falla_en_Titulo()
    {
        var solicitud = new PublicarComunicadoCommand(null!, "Texto de prueba.", "Todos");
        Assert.Equal(["Titulo"], Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Publicar_sin_texto_falla_en_Texto(string texto)
    {
        var solicitud = new PublicarComunicadoCommand("Aviso", texto, "Todos");
        Assert.Equal(["Texto"], Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Fact]
    public void Publicar_titulo_con_espacios_al_final_se_mide_recortado_y_pasa_dentro_del_maximo()
    {
        var solicitud = new PublicarComunicadoCommand(new string('a', Comunicado.TituloMaximo) + "   ", "Texto de prueba.", "Todos");
        Assert.Empty(Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Fact]
    public void Publicar_titulo_mas_largo_que_el_maximo_una_vez_recortado_falla_en_Titulo()
    {
        var solicitud = new PublicarComunicadoCommand(new string('a', Comunicado.TituloMaximo + 1), "Texto de prueba.", "Todos");
        Assert.Equal(["Titulo"], Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Fact]
    public void Publicar_texto_mas_largo_que_el_maximo_una_vez_recortado_falla_en_Texto()
    {
        var solicitud = new PublicarComunicadoCommand("Aviso", new string('a', Comunicado.TextoMaximo + 1), "Todos");
        Assert.Equal(["Texto"], Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Theory]
    [InlineData("Nadie")]
    [InlineData("2")]
    [InlineData("todos")]
    public void Publicar_destinatario_invalido_falla_en_Destinatario(string destinatario)
    {
        var solicitud = new PublicarComunicadoCommand("Aviso", "Texto de prueba.", destinatario);
        Assert.Equal(["Destinatario"], Campos(new PublicarComunicadoValidator(), solicitud));
    }

    [Fact]
    public void Editar_texto_vacio_falla_en_Texto()
    {
        var solicitud = new EditarComunicadoCommand(Guid.NewGuid(), "Aviso", "   ", "Todos");
        Assert.Equal(["Texto"], Campos(new EditarComunicadoValidator(), solicitud));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Listar_recientes_cero_o_negativo_falla_en_Recientes(int? recientes)
    {
        var solicitud = new ListarComunicadosQuery(recientes);
        Assert.Equal(["Recientes"], Campos(new ListarComunicadosValidator(), solicitud));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(3)]
    public void Listar_recientes_nulo_o_positivo_no_tiene_errores(int? recientes)
    {
        var solicitud = new ListarComunicadosQuery(recientes);
        Assert.Empty(Campos(new ListarComunicadosValidator(), solicitud));
    }
}
