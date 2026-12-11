using System.Globalization;
using System.Threading;
using Menus.Client;
using Xunit;

namespace Menus.Client.Tests;

/// <summary>Pruebas de formato es-ES para porcentajes y decimales (#473).
/// Verifican que el helper <see cref="FormatoEsEs"/> produce salida es-ES aunque el hilo use en-US.</summary>
public sealed class FormatoEsEsTests
{
    [Fact]
    public void Porcentaje_0_55_devuelve_55_con_espacio_antes_del_simbolo()
    {
        // en-US: "55%", es-ES: "55 %"
        Assert.Equal("55 %", FormatoEsEs.Porcentaje(0.55));
    }

    [Fact]
    public void Porcentaje_0_555_devuelve_55_5_con_coma_y_espacio()
    {
        // en-US: "55.5%", es-ES: "55,5 %"
        Assert.Equal("55,5 %", FormatoEsEs.PorcentajeConUnDecimal(0.555));
    }

    [Fact]
    public void Decimal_5_5_devuelve_5_5_con_coma()
    {
        // en-US: "5.5", es-ES: "5,5"
        Assert.Equal("5,5", FormatoEsEs.Decimal(5.5));
    }

    [Fact]
    public void Decimal_0_5_devuelve_0_5_con_coma()
    {
        // en-US: "0.5", es-ES: "0,5"
        Assert.Equal("0,5", FormatoEsEs.Decimal(0.5));
    }

    [Fact]
    public void DecimalConSigno_0_5_devuelve_mas_0_5()
    {
        Assert.Equal("+0,5", FormatoEsEs.DecimalConSigno(0.5));
    }

    [Fact]
    public void DecimalConSigno_menos_0_25_devuelve_menos_0_25()
    {
        Assert.Equal("-0,25", FormatoEsEs.DecimalConSigno(-0.25));
    }

    [Fact]
    public void PorcentajeCalculado_75_5_devuelve_75_5_con_espacio()
    {
        Assert.Equal("75,5 %", FormatoEsEs.PorcentajeCalculado(75.5));
        Assert.Equal("75,5 %", FormatoEsEs.PorcentajeCalculado(75.5m));
    }

    [Fact]
    public void PorcentajeCalculado_75_devuelve_75_sin_decimal()
    {
        Assert.Equal("75 %", FormatoEsEs.PorcentajeCalculado(75.0));
        Assert.Equal("75 %", FormatoEsEs.PorcentajeCalculado(75m));
    }

    [Fact]
    public void Las_sobrecargas_decimal_producen_lo_mismo_que_las_de_double()
    {
        Assert.Equal(FormatoEsEs.Porcentaje(0.55), FormatoEsEs.Porcentaje(0.55m));
        Assert.Equal(FormatoEsEs.Decimal(5.5), FormatoEsEs.Decimal(5.5m));
        Assert.Equal(FormatoEsEs.DecimalConSigno(-0.25), FormatoEsEs.DecimalConSigno(-0.25m));
        Assert.Equal(FormatoEsEs.PorcentajeCalculado(75.5), FormatoEsEs.PorcentajeCalculado(75.5m));
    }

    [Fact]
    public void Helper_no_depende_de_CultureInfo_CurrentCulture()
    {
        // Fuerza cultura del hilo a en-US (punto decimal)
        var anterior = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("en-US");

            // El helper sigue devolviendo formato es-ES
            Assert.Equal("55 %", FormatoEsEs.Porcentaje(0.55));
            Assert.Equal("55,5 %", FormatoEsEs.PorcentajeConUnDecimal(0.555));
            Assert.Equal("5,5", FormatoEsEs.Decimal(5.5));
            Assert.Equal("0,5", FormatoEsEs.Decimal(0.5));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = anterior;
            Thread.CurrentThread.CurrentUICulture = anterior;
        }
    }
}
