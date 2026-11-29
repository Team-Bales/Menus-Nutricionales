namespace Menus.Application.Tests.IA;

using Menus.Application.IA;
using Xunit;

/// <summary>
/// Pruebas de <see cref="VerificadorDeCifras"/> (issue #327, contrato de IA §6 punto 2 y §10): la respuesta del
/// modelo solo puede decir cifras que estaban en la entrada.
/// </summary>
public sealed class VerificadorDeCifrasTests
{
    private static ResultadoDeVerificacion Verificar(string respuesta, params double[] cifras)
        => VerificadorDeCifras.Verificar(respuesta, cifras);

    #region Criterios de aceptación de #327

    [Fact]
    public void Rechaza_una_cifra_inventada()
    {
        var resultado = Verificar("La tasa de aceptación fue del 82 % y el resultado bajó a 3.", 82, 4);

        Assert.False(resultado.EsConfiable);
        Assert.Equal(["3"], resultado.CifrasNoVerificadas);
    }

    [Theory]
    [InlineData("El resultado medio fue 3,7.", 3.6666)]
    [InlineData("El resultado medio fue 3.7.", 3.6666)]
    [InlineData("Se sirvieron unos 46 menús.", 45.6)]
    [InlineData("La media fue 3,67.", 3.6666)]
    public void Acepta_una_cifra_redondeada(string respuesta, double cifra)
        => Assert.True(Verificar(respuesta, cifra).EsConfiable);

    [Theory]
    [InlineData("La media fue 3,8.", 3.6666)]
    [InlineData("La media fue 3,66.", 3.6666)]
    [InlineData("Se sirvieron 47 menús.", 45.6)]
    public void Rechaza_un_redondeo_que_no_corresponde(string respuesta, double cifra)
        => Assert.False(Verificar(respuesta, cifra).EsConfiable);

    [Theory]
    [InlineData("La tasa fue 0,82.")]
    [InlineData("La tasa fue 0.82.")]
    public void Acepta_decimales_con_coma_y_con_punto(string respuesta)
        => Assert.True(Verificar(respuesta, 0.82).EsConfiable);

    [Theory]
    [InlineData("Aceptó el 82 % de los ítems.", 0.82)]
    [InlineData("Aceptó el 82% de los ítems.", 0.82)]
    [InlineData("Aceptó el 82 por ciento de los ítems.", 0.82)]
    [InlineData("Aceptó el 82 % de los ítems.", 82)]
    [InlineData("Aceptó el 81,6 % de los ítems.", 0.8158)]
    public void Acepta_porcentajes_en_escala_0_100_y_0_1(string respuesta, double cifra)
        => Assert.True(Verificar(respuesta, cifra).EsConfiable);

    [Fact]
    public void Un_porcentaje_redondeado_de_mas_se_rechaza()
        => Assert.False(Verificar("Aceptó el 80 % de los ítems.", 0.8158).EsConfiable);

    [Fact]
    public void Un_numero_sin_porcentaje_no_se_lee_como_fraccion()
        => Assert.False(Verificar("La tasa fue 82.", 0.82).EsConfiable);

    #endregion

    #region Formatos de número

    [Theory]
    [InlineData("Hay 1.234,5 gramos.", 1234.5)]
    [InlineData("Hay 1,234.5 gramos.", 1234.5)]
    [InlineData("Hay 1.234.567 registros.", 1234567)]
    [InlineData("Hay 1.234 registros.", 1234)]
    [InlineData("La cifra es 1.234.", 1.234)]
    public void Reconoce_separadores_de_miles_y_lecturas_ambiguas(string respuesta, double cifra)
        => Assert.True(Verificar(respuesta, cifra).EsConfiable);

    [Fact]
    public void Con_mas_de_tres_digitos_enteros_tres_decimales_no_se_leen_como_miles()
    {
        Assert.False(Verificar("La cifra es 1234,567.", 1234567).EsConfiable);
        Assert.True(Verificar("La cifra es 1234,567.", 1234.567).EsConfiable);
    }

    [Fact]
    public void Un_decimal_que_empieza_por_cero_no_se_lee_como_miles()
        => Assert.False(Verificar("La cifra es 0,456.", 456).EsConfiable);

    [Fact]
    public void Un_formato_irreconocible_exige_cada_grupo_de_digitos()
    {
        var resultado = Verificar("Valor 1.23.4 registrado.", 1, 23);

        Assert.False(resultado.EsConfiable);
        Assert.Equal(["1.23.4"], resultado.CifrasNoVerificadas);
    }

    [Fact]
    public void Compara_el_valor_absoluto_porque_el_signo_va_en_palabras()
    {
        Assert.True(Verificar("El resultado bajó 0,5 puntos.", -0.5).EsConfiable);
        Assert.True(Verificar("Variación: -0,5.", 0.5).EsConfiable);
    }

    [Fact]
    public void Un_rango_se_verifica_numero_a_numero()
    {
        Assert.True(Verificar("Entre 2 y 3 servicios, o 2-3.", 2, 3).EsConfiable);
        Assert.False(Verificar("Entre 2-4 servicios.", 2, 3).EsConfiable);
    }

    [Fact]
    public void Una_fecha_absoluta_que_no_esta_en_la_entrada_se_rechaza()
    {
        var resultado = Verificar("Valorado el 28/11/2026.", 3);

        Assert.Equal(["28", "11", "2026"], resultado.CifrasNoVerificadas);
    }

    [Theory]
    [InlineData("La media fue ,5.")]
    [InlineData("La media fue .5.")]
    public void Un_decimal_sin_cero_inicial_se_lee_como_fraccion(string respuesta)
    {
        Assert.False(Verificar(respuesta, 5).EsConfiable);
        Assert.True(Verificar(respuesta, 0.5).EsConfiable);
    }

    [Fact]
    public void Un_numero_tras_un_punto_pegado_a_una_palabra_se_verifica()
        => Assert.Equal(["5"], Verificar("Rechazó varios ítems.5 de ellos eran postres.", 3).CifrasNoVerificadas);

    [Theory]
    [InlineData("Aceptó el ٤٥ % de los ítems.")]
    [InlineData("Aceptó el ４５ % de los ítems.")]
    public void Digitos_no_ascii_no_lanzan_y_se_rechazan(string respuesta)
    {
        var resultado = Verificar(respuesta, 45, 0.45);

        Assert.False(resultado.EsConfiable);
        Assert.Single(resultado.CifrasNoVerificadas);
    }

    [Fact]
    public void La_tolerancia_es_la_del_redondeo_tambien_con_muchos_decimales()
    {
        Assert.False(Verificar("Contiene 0,0000000001 g.", 0).EsConfiable);
        Assert.True(Verificar("Contiene 0,0000000001 g.", 0.00000000012).EsConfiable);
    }

    [Fact]
    public void La_tolerancia_admite_el_redondeo_exacto_a_la_mitad()
        => Assert.True(Verificar("La media fue 45,7.", 45.65).EsConfiable);

    [Fact]
    public void Los_miles_separados_por_espacio_se_verifican_por_separado()
        => Assert.Equal(["1", "234"], Verificar("Hay 1 234 menús.", 1234).CifrasNoVerificadas);

    [Fact]
    public void Una_respuesta_sin_numeros_es_confiable()
        => Assert.True(Verificar("El paciente aceptó la mayoría de los platos.").EsConfiable);

    [Fact]
    public void Lista_cada_cifra_no_verificada_tal_como_aparece()
    {
        var resultado = Verificar("Tasa 0,82; media 3,5; total 12.", 0.82);

        Assert.Equal(["3,5", "12"], resultado.CifrasNoVerificadas);
    }

    #endregion

    #region Números que se ignoran

    [Fact]
    public void Ignora_los_marcadores_de_lista_al_principio_de_linea()
    {
        const string respuesta = "Recomendaciones:\n1. Ofrecer el plato fuerte.\n  2) Revisar el postre.\n3. Tasa: 82 %.";

        Assert.True(Verificar(respuesta, 0.82).EsConfiable);
    }

    [Fact]
    public void Un_marcador_de_lista_al_principio_de_la_respuesta_se_ignora()
        => Assert.True(Verificar("1. Ofrecer el plato fuerte.\n2. Revisar el postre.").EsConfiable);

    [Fact]
    public void Una_cifra_al_principio_de_la_respuesta_se_verifica()
    {
        Assert.True(Verificar("82 % de aceptación en el último menú.", 0.82).EsConfiable);
        Assert.Equal(["90"], Verificar("90 % de aceptación en el último menú.", 0.82).CifrasNoVerificadas);
    }

    [Fact]
    public void Un_numero_con_punto_en_medio_de_la_linea_no_es_un_marcador()
        => Assert.False(Verificar("La media fue 4. Luego bajó.", 3).EsConfiable);

    [Theory]
    [InlineData("Es la 1.ª valoración.")]
    [InlineData("Es la 2ª valoración.")]
    [InlineData("Es el 3er servicio.")]
    [InlineData("Es el 2do servicio.")]
    [InlineData("Es el 1.º servicio.")]
    public void Ignora_los_ordinales(string respuesta)
        => Assert.True(Verificar(respuesta).EsConfiable);

    [Fact]
    public void Los_grados_no_son_un_ordinal()
        => Assert.False(Verificar("Temperatura de 37° al servir.").EsConfiable);

    [Theory]
    [InlineData("Paso 2: explicar el menú.")]
    [InlineData("Ver el punto 3.")]
    [InlineData("La opción 1 es la mejor.")]
    [InlineData("Sección 4 del guion.")]
    [InlineData("Recomendación 2: más agua.")]
    public void Ignora_la_numeracion_en_palabras(string respuesta)
        => Assert.True(Verificar(respuesta).EsConfiable);

    [Theory]
    [InlineData("P1 y P2 aceptaron el menú.")]
    [InlineData("Según el reporte-4, la tasa es estable.")]
    [InlineData("Aporta vitamina B12.")]
    [InlineData("Datos de fuente_3.")]
    public void Ignora_los_codigos_pegados_a_letras(string respuesta)
        => Assert.True(Verificar(respuesta).EsConfiable);

    [Fact]
    public void Una_unidad_pegada_detras_no_oculta_la_cifra()
        => Assert.False(Verificar("Contiene 10mg de hierro.", 5).EsConfiable);

    #endregion

    #region Textos de entrada (Resumen de los bloques)

    [Fact]
    public void Acepta_numeros_que_estaban_en_el_resumen_aunque_no_en_las_cifras()
    {
        var resultado = VerificadorDeCifras.Verificar(
            "Paciente de 18-39 años, valorado hace 3 días con un 4 en una escala de 1 a 5.",
            [4],
            ["Rango de edad 18-39. Valoración: hace 3 días. Resultado 4 (escala de 1 a 5)."]);

        Assert.True(resultado.EsConfiable);
    }

    [Fact]
    public void Un_porcentaje_del_resumen_vale_tambien_como_fraccion()
    {
        var resultado = VerificadorDeCifras.Verificar("La tasa fue 0,82.", [], ["Aceptación: 82 %."]);

        Assert.True(resultado.EsConfiable);
    }

    [Fact]
    public void Un_numero_que_no_esta_ni_en_cifras_ni_en_el_resumen_se_rechaza()
    {
        var resultado = VerificadorDeCifras.Verificar("Valorado hace 5 días.", [4], ["Valoración: hace 3 días."]);

        Assert.Equal(["5"], resultado.CifrasNoVerificadas);
    }

    [Fact]
    public void Ignora_textos_de_entrada_nulos_y_cifras_no_finitas()
    {
        var resultado = VerificadorDeCifras.Verificar(
            "Resultado 4.",
            [double.NaN, double.PositiveInfinity, 4],
            [null!, "sin números"]);

        Assert.True(resultado.EsConfiable);
    }

    #endregion

    #region Argumentos y resultado

    [Fact]
    public void Una_respuesta_nula_lanza_ArgumentNullException()
        => Assert.Throws<ArgumentNullException>(() => VerificadorDeCifras.Verificar(null!, []));

    [Fact]
    public void Cifras_nulas_lanza_ArgumentNullException()
        => Assert.Throws<ArgumentNullException>(() => VerificadorDeCifras.Verificar("texto", null!));

    [Fact]
    public void El_resultado_copia_la_lista_de_cifras_no_verificadas()
    {
        var origen = new List<string> { "3" };
        var resultado = new ResultadoDeVerificacion(origen);
        origen.Add("4");

        Assert.Equal(["3"], resultado.CifrasNoVerificadas);
        Assert.False(resultado.EsConfiable);
    }

    [Fact]
    public void El_resultado_sin_cifras_no_verificadas_es_confiable()
        => Assert.True(new ResultadoDeVerificacion([]).EsConfiable);

    [Fact]
    public void El_resultado_rechaza_una_lista_nula()
        => Assert.Throws<ArgumentNullException>(() => new ResultadoDeVerificacion(null!));

    #endregion
}
