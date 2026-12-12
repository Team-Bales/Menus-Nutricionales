namespace Menus.Architecture.Tests;

/// <summary>
/// Protege la regla de dependencia de Clean Architecture (#539): el dominio no depende de nada del proyecto; la
/// aplicación solo del dominio; el cliente Blazor de ninguna capa del servidor. Las referencias circulares ya no
/// compilan, así que lo que estas pruebas cazan son las dependencias que sí compilarían: paquetes de
/// infraestructura o de web en las capas internas, y el cliente colándose en el servidor (o al revés).
/// </summary>
public sealed class DependenciaEntreCapasTests
{
    private static readonly string[] CapasExternas = [Capas.Application, Capas.Infrastructure, Capas.Api, Capas.Client];

    // ---- Dominio ----

    [Fact]
    public void El_dominio_no_usa_ninguna_otra_capa_ni_paquetes_de_infraestructura()
    {
        var prohibidos = CapasExternas.Concat(Capas.PaquetesDeInfraestructura);

        Assert.Empty(Capas.Infracciones(Capas.EnsambladosUsados(Capas.Domain), prohibidos));
    }

    [Fact]
    public void El_dominio_no_declara_referencias_a_otros_proyectos()
    {
        Assert.Empty(Capas.ProyectosReferenciados(Capas.Domain));
    }

    [Fact]
    public void El_dominio_no_declara_paquetes_de_infraestructura()
    {
        Assert.Empty(Capas.Infracciones(Capas.PaquetesReferenciados(Capas.Domain), Capas.PaquetesDeInfraestructura));
    }

    // ---- Aplicación ----

    [Fact]
    public void La_aplicacion_no_usa_la_infraestructura_ni_la_api_ni_el_cliente_ni_sus_paquetes()
    {
        var prohibidos = new[] { Capas.Infrastructure, Capas.Api, Capas.Client }.Concat(Capas.PaquetesDeInfraestructura);

        Assert.Empty(Capas.Infracciones(Capas.EnsambladosUsados(Capas.Application), prohibidos));
    }

    [Fact]
    public void La_aplicacion_solo_declara_una_referencia_a_otro_proyecto_el_dominio()
    {
        Assert.Equal([Capas.Domain], Capas.ProyectosReferenciados(Capas.Application));
    }

    [Fact]
    public void La_aplicacion_no_declara_paquetes_de_infraestructura()
    {
        Assert.Empty(Capas.Infracciones(Capas.PaquetesReferenciados(Capas.Application), Capas.PaquetesDeInfraestructura));
    }

    // ---- Cliente ----

    [Fact]
    public void El_cliente_no_usa_ninguna_capa_del_servidor()
    {
        var prohibidos = new[] { Capas.Domain, Capas.Application, Capas.Infrastructure, Capas.Api };

        Assert.Empty(Capas.Infracciones(Capas.EnsambladosUsados(Capas.Client), prohibidos));
    }

    [Fact]
    public void El_cliente_no_declara_referencias_a_otros_proyectos()
    {
        Assert.Empty(Capas.ProyectosReferenciados(Capas.Client));
    }

    // ---- Infraestructura y API ----

    [Fact]
    public void La_infraestructura_no_usa_la_api_ni_el_cliente()
    {
        Assert.Empty(Capas.Infracciones(Capas.EnsambladosUsados(Capas.Infrastructure), [Capas.Api, Capas.Client]));
    }

    [Fact]
    public void La_infraestructura_solo_declara_referencias_a_dominio_y_aplicacion()
    {
        Assert.Equal([Capas.Domain, Capas.Application], Capas.ProyectosReferenciados(Capas.Infrastructure));
    }

    [Fact]
    public void La_api_no_usa_el_cliente()
    {
        Assert.Empty(Capas.Infracciones(Capas.EnsambladosUsados(Capas.Api), [Capas.Client]));
    }

    [Fact]
    public void La_api_solo_declara_referencias_a_aplicacion_e_infraestructura()
    {
        Assert.Equal([Capas.Application, Capas.Infrastructure], Capas.ProyectosReferenciados(Capas.Api));
    }

    // ---- El detector mismo ----

    [Fact]
    public void El_detector_senala_un_paquete_prohibido_y_sus_subespacios_de_nombres()
    {
        var referencias = new[] { "System.Runtime", "Npgsql", "Npgsql.EntityFrameworkCore.PostgreSQL", "NpgsqlFalso" };

        var infracciones = Capas.Infracciones(referencias, Capas.PaquetesDeInfraestructura);

        Assert.Equal(["Npgsql", "Npgsql.EntityFrameworkCore.PostgreSQL"], infracciones);
    }

    [Fact]
    public void El_detector_senala_una_capa_prohibida_aunque_sea_la_unica_referencia()
    {
        Assert.Equal([Capas.Infrastructure], Capas.Infracciones([Capas.Infrastructure], [Capas.Infrastructure]));
    }

    [Fact]
    public void El_detector_no_senala_nada_si_no_hay_coincidencias()
    {
        Assert.Empty(Capas.Infracciones(["System.Runtime", "Menus.Domain"], [Capas.Application, .. Capas.PaquetesDeInfraestructura]));
    }
}
