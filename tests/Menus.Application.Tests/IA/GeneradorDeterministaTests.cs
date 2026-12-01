using Menus.Application.IA;
using Menus.Application.IA.Orquestacion;
using Menus.Application.IA.Proveedores;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas del generador determinista (#328, contrato de IA §7): la explicación de una valoración con una plantilla
/// hecha a partir de las cifras de los bloques <c>valoracion</c> y <c>aceptacion</c>, sin el modelo.
/// </summary>
public sealed class GeneradorDeterministaTests
{
    private static readonly GeneradorDeterminista Generador = new();

    // ---- bloques como los arman los proveedores (#325) ----

    private static BloqueDeContexto Valoracion(int valor) => new(
        ProveedorDeValoracion.NombreFuente,
        1,
        $"Valoración nutricional del paciente sobre el menú valorado: X ({valor} de 5).",
        new Dictionary<string, double> { ["valoracion.valor"] = valor, ["valoracion.maximo"] = 5 });

    /// <summary>Un bloque de aceptación con la tasa global, la de cada nivel indicado y, si se dan, los rechazados.</summary>
    private static BloqueDeContexto Aceptacion(
        (int Aceptados, int Total) global,
        IEnumerable<(string Nivel, int Aceptados, int Total)>? niveles = null,
        string? rechazados = null)
    {
        var cifras = new Dictionary<string, double>();
        Registrar(cifras, "aceptacion.global", global.Aceptados, global.Total);
        foreach (var (nivel, aceptados, total) in niveles ?? [])
        {
            Registrar(cifras, $"aceptacion.nivel.{nivel}", aceptados, total);
        }

        var resumen = "Aceptación del paciente en el menú valorado: aceptó el ... de los ítems servidos.";
        if (rechazados is not null)
        {
            resumen += $" {ProveedorDeAceptacion.PrefijoDeRechazados}{rechazados}.";
        }

        return new BloqueDeContexto(ProveedorDeAceptacion.NombreFuente, 1, resumen, cifras);
    }

    private static void Registrar(Dictionary<string, double> cifras, string clave, int aceptados, int total)
    {
        cifras[$"{clave}.porcentaje"] = Math.Round(aceptados * 100.0 / total, MidpointRounding.AwayFromZero);
        cifras[$"{clave}.aceptados"] = aceptados;
        cifras[$"{clave}.total"] = total;
    }

    private static string Seccion(RespuestaIADto respuesta, string titulo)
        => Assert.Single(respuesta.Secciones, s => s.Titulo == titulo).Texto;

    // ---- resultado alto, intermedio y bajo ----

    [Fact]
    public void Un_resultado_alto_con_buena_aceptacion_se_explica_como_favorable()
    {
        var respuesta = Generador.Explicar(
        [
            Valoracion(4),
            Aceptacion((9, 10), [("bajo", 5, 5), ("alto", 4, 5)], "Guiso (nivel Alto), rechazado 1 de 1 veces"),
        ]);

        Assert.Equal(
            "La valoración nutricional del menú fue «Buena» (4 de 5), un resultado favorable. "
            + "Se aceptó el 90 % de los ítems servidos (9 de 10), una aceptación alta.",
            respuesta.Resumen);
        Assert.Equal(
            "El resultado se mide de 1 a 5. «Buena» (4) está por encima del valor intermedio (3).",
            Seccion(respuesta, GeneradorDeterminista.TituloResultado));
        Assert.Equal(
            "Se aceptó el 90 % de los ítems servidos (9 de 10). Por nivel calórico: Bajo 100 % (5 de 5); Alto 80 % (4 de 5). "
            + "La aceptación más baja fue en los ítems de nivel Alto.",
            Seccion(respuesta, GeneradorDeterminista.TituloAceptacion));
        Assert.Equal(
            "Los ítems más rechazados fueron: Guiso (nivel Alto), rechazado 1 de 1 veces.",
            Seccion(respuesta, GeneradorDeterminista.TituloRechazados));
        Assert.Equal(["valoracion", "aceptacion"], respuesta.FuentesUsadas);
    }

    [Fact]
    public void Un_resultado_bajo_con_poca_aceptacion_se_explica_como_desfavorable()
    {
        var respuesta = Generador.Explicar([Valoracion(1), Aceptacion((2, 7))]);

        Assert.Equal(
            "La valoración nutricional del menú fue «Muy mala» (1 de 5), un resultado desfavorable. "
            + "Se aceptó el 29 % de los ítems servidos (2 de 7), una aceptación baja.",
            respuesta.Resumen);
        Assert.Equal(
            "El resultado se mide de 1 a 5. «Muy mala» (1) está por debajo del valor intermedio (3).",
            Seccion(respuesta, GeneradorDeterminista.TituloResultado));
    }

    [Fact]
    public void Un_resultado_intermedio_con_aceptacion_media()
    {
        var respuesta = Generador.Explicar([Valoracion(3), Aceptacion((6, 10))]);

        Assert.Equal(
            "La valoración nutricional del menú fue «Normal» (3 de 5), un resultado intermedio. "
            + "Se aceptó el 60 % de los ítems servidos (6 de 10), una aceptación media.",
            respuesta.Resumen);
        Assert.Equal(
            "El resultado se mide de 1 a 5. «Normal» (3) es el valor intermedio.",
            Seccion(respuesta, GeneradorDeterminista.TituloResultado));
    }

    [Theory]
    [InlineData(75, "alta")]
    [InlineData(74, "media")]
    [InlineData(50, "media")]
    [InlineData(49, "baja")]
    public void Los_umbrales_de_la_aceptacion(int aceptados, string nivel)
    {
        var respuesta = Generador.Explicar([Aceptacion((aceptados, 100))]);

        Assert.EndsWith($"una aceptación {nivel}.", respuesta.Resumen);
    }

    // ---- sin datos ----

    [Fact]
    public void Sin_bloques_dice_que_no_hay_datos()
    {
        var respuesta = Generador.Explicar([]);

        Assert.Equal(GeneradorDeterminista.SinDatos, respuesta.Resumen);
        Assert.Empty(respuesta.Secciones);
        Assert.Empty(respuesta.FuentesUsadas);
    }

    [Fact]
    public void Con_la_valoracion_pero_sin_consumos_lo_dice()
    {
        var respuesta = Generador.Explicar([Valoracion(4)]);

        Assert.Equal(
            "La valoración nutricional del menú fue «Buena» (4 de 5), un resultado favorable. " + GeneradorDeterminista.SinConsumos,
            respuesta.Resumen);
        Assert.Single(respuesta.Secciones);
        Assert.Equal(["valoracion"], respuesta.FuentesUsadas);
    }

    [Fact]
    public void Con_solo_la_aceptacion_explica_la_aceptacion()
    {
        var respuesta = Generador.Explicar([Aceptacion((9, 10))]);

        Assert.Equal("Se aceptó el 90 % de los ítems servidos (9 de 10), una aceptación alta.", respuesta.Resumen);
        Assert.DoesNotContain(respuesta.Secciones, s => s.Titulo == GeneradorDeterminista.TituloResultado);
        Assert.Equal(["aceptacion"], respuesta.FuentesUsadas);
    }

    [Fact]
    public void Un_bloque_sin_las_cifras_esperadas_se_trata_como_si_no_estuviera()
    {
        var valoracionRara = new BloqueDeContexto(ProveedorDeValoracion.NombreFuente, 1, "texto", new Dictionary<string, double> { ["valoracion.valor"] = 9 });
        var aceptacionVacia = new BloqueDeContexto(ProveedorDeAceptacion.NombreFuente, 1, "texto", null);

        var respuesta = Generador.Explicar([valoracionRara, aceptacionVacia]);

        Assert.Equal(GeneradorDeterminista.SinDatos, respuesta.Resumen);
        Assert.Empty(respuesta.FuentesUsadas);
    }

    [Theory]
    [InlineData("valoracion", "valoracion.maximo=5")]
    [InlineData("valoracion", "valoracion.valor=9;valoracion.maximo=5")]
    [InlineData("aceptacion", "aceptacion.global.porcentaje=50")]
    [InlineData("aceptacion", "aceptacion.global.porcentaje=50;aceptacion.global.aceptados=1")]
    public void Un_bloque_con_cifras_incompletas_o_fuera_de_la_escala_se_ignora(string fuente, string cifras)
    {
        var dic = cifras.Split(';').Select(c => c.Split('=')).ToDictionary(c => c[0], c => double.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture));

        var respuesta = Generador.Explicar([new BloqueDeContexto(fuente, 1, "texto", dic)]);

        Assert.Equal(GeneradorDeterminista.SinDatos, respuesta.Resumen);
    }

    [Fact]
    public void Las_otras_fuentes_no_entran_en_la_explicacion()
    {
        var ficha = new BloqueDeContexto("ficha", 1, "Avena: 389 kcal.", new Dictionary<string, double> { ["ficha.1.kcal"] = 389 });

        var respuesta = Generador.Explicar([ficha, Valoracion(4)]);

        Assert.Equal(["valoracion"], respuesta.FuentesUsadas);
        Assert.DoesNotContain("389", respuesta.Resumen);
    }

    // ---- ítems rechazados y niveles ----

    [Fact]
    public void Sin_rechazos_lo_dice()
    {
        var respuesta = Generador.Explicar([Aceptacion((7, 7))]);

        Assert.Equal("No se rechazó ningún ítem.", Seccion(respuesta, GeneradorDeterminista.TituloRechazados));
    }

    [Fact]
    public void Con_rechazos_que_no_se_pueden_nombrar_no_hay_seccion_de_rechazados()
    {
        // El proveedor no nombra un ítem que ya no está en el catálogo, pero la tasa global lo cuenta.
        var respuesta = Generador.Explicar([Aceptacion((6, 7))]);

        Assert.DoesNotContain(respuesta.Secciones, s => s.Titulo == GeneradorDeterminista.TituloRechazados);
    }

    [Fact]
    public void Con_un_solo_nivel_o_con_todos_iguales_no_compara_niveles()
    {
        var unNivel = Generador.Explicar([Aceptacion((4, 5), [("medio", 4, 5)])]);
        var iguales = Generador.Explicar([Aceptacion((8, 10), [("bajo", 4, 5), ("alto", 4, 5)])]);

        Assert.Equal(
            "Se aceptó el 80 % de los ítems servidos (4 de 5). Por nivel calórico: Medio 80 % (4 de 5).",
            Seccion(unNivel, GeneradorDeterminista.TituloAceptacion));
        Assert.DoesNotContain("más baja", Seccion(iguales, GeneradorDeterminista.TituloAceptacion));
    }

    // ---- forma de la respuesta ----

    [Fact]
    public void La_salida_es_estable_no_es_de_la_IA_y_no_recomienda()
    {
        IReadOnlyList<BloqueDeContexto> bloques = [Valoracion(2), Aceptacion((3, 6), [("medio", 1, 3), ("alto", 2, 3)], "Arroz (nivel Medio), rechazado 2 de 3 veces")];

        var primera = Generador.Explicar(bloques);
        var segunda = Generador.Explicar(bloques);

        Assert.Equal(primera.Resumen, segunda.Resumen);
        Assert.Equal(primera.Secciones.Select(s => (s.Titulo, s.Texto)), segunda.Secciones.Select(s => (s.Titulo, s.Texto)));
        Assert.False(primera.GeneradoPorIA);
        Assert.Empty(primera.Recomendaciones);
        Assert.Empty(primera.Advertencias);
    }

    [Fact]
    public void Sin_bloques_nulos()
        => Assert.Throws<ArgumentNullException>(() => Generador.Explicar(null!));
}
