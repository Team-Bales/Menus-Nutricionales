using System.Text.Json;
using System.Text.Json.Serialization;

using Menus.Application.GeneracionDeMenus;

namespace Menus.Application.Tests.GeneracionDeMenus;

/// <summary>Pruebas unitarias directas de <see cref="ConversorDeEstrategiaDeGeneracion" /> (#540, #563).</summary>
/// <remarks>
/// Las pruebas del conversor vivían en Menus.Api.Tests (integración) y codecov mide el proyecto
/// Menus.Application con sus propias pruebas, por lo que esta clase cubre todas las ramas del conversor
/// sin cambiar su comportamiento.
/// </remarks>
public sealed class ConversorDeEstrategiaDeGeneracionTests
{
    private static readonly JsonSerializerOptions Opciones = new()
    {
        Converters = { new ConversorDeEstrategiaDeGeneracion() },
    };

    [Theory]
    [InlineData("\"Aleatoria\"", EstrategiaDeGeneracion.Aleatoria)]
    [InlineData("\"aleatoria\"", EstrategiaDeGeneracion.Aleatoria)]
    [InlineData("\"ALEATORIA\"", EstrategiaDeGeneracion.Aleatoria)]
    [InlineData("\"EquilibradaPorNivelCalorico\"", EstrategiaDeGeneracion.EquilibradaPorNivelCalorico)]
    public void Lee_un_nombre_de_cadena_valido_con_distinto_caso(string json, EstrategiaDeGeneracion esperada)
    {
        var estrategia = JsonSerializer.Deserialize<EstrategiaDeGeneracion>(json, Opciones);

        Assert.Equal(esperada, estrategia);
    }

    [Theory]
    [InlineData("0", EstrategiaDeGeneracion.Aleatoria)]
    [InlineData("1", EstrategiaDeGeneracion.EquilibradaPorNivelCalorico)]
    public void Lee_un_entero_definido(string json, EstrategiaDeGeneracion esperada)
    {
        var estrategia = JsonSerializer.Deserialize<EstrategiaDeGeneracion>(json, Opciones);

        Assert.Equal(esperada, estrategia);
    }

    [Theory]
    [InlineData("\"Desconocida\"")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("true")]
    [InlineData("1.5")]
    [InlineData("99")]
    [InlineData("-1")]
    [InlineData("\"99\"")]
    [InlineData("\"-1\"")]
    [InlineData("\"2\"")]
    public void Rechaza_valores_invalidos_con_JsonException(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<EstrategiaDeGeneracion>(json, Opciones));
    }

    [Theory]
    [InlineData("\"Aleatoria\"", EstrategiaDeGeneracion.Aleatoria)]
    [InlineData("\"aleatoria\"", EstrategiaDeGeneracion.Aleatoria)]
    [InlineData("\"EquilibradaPorNivelCalorico\"", EstrategiaDeGeneracion.EquilibradaPorNivelCalorico)]
    [InlineData("0", EstrategiaDeGeneracion.Aleatoria)]
    [InlineData("1", EstrategiaDeGeneracion.EquilibradaPorNivelCalorico)]
    public void Lee_con_lector_directo_valores_validos(string json, EstrategiaDeGeneracion esperada)
    {
        Assert.Equal(esperada, LeeConLector(json));
    }

    [Theory]
    [InlineData("\"Desconocida\"")]
    [InlineData("99")]
    [InlineData("-1")]
    [InlineData("\"99\"")]
    [InlineData("\"-1\"")]
    [InlineData("\"2\"")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("true")]
    public void Lee_con_lector_directo_valores_invalidos_lanza_JsonException(string json)
    {
        Assert.Throws<JsonException>(() => LeeConLector(json));
    }

    /// <summary>
    /// Un token numérico decimal (p. ej. <c>1.5</c>) llega como <see cref="JsonTokenType.Number"/> al lector
    /// directo y <see cref="Utf8JsonReader.GetInt32"/> lanza <see cref="FormatException"/> antes de
    /// que el conversor pueda emitir su propio <see cref="JsonException"/>; <see cref="JsonSerializer"/> lo
    /// envuelve como <see cref="JsonException"/> (cubierto por
    /// <see cref="Rechaza_valores_invalidos_con_JsonException"/>).
    /// </summary>
    [Fact]
    public void Lee_con_lector_directo_un_decimal_lanza_excepcion_de_conversion()
    {
        Assert.Throws<FormatException>(() => LeeConLector("1.5"));
    }

    [Theory]
    [InlineData(EstrategiaDeGeneracion.Aleatoria, "0")]
    [InlineData(EstrategiaDeGeneracion.EquilibradaPorNivelCalorico, "1")]
    public void Escribe_el_valor_entero_de_la_estrategia(EstrategiaDeGeneracion valor, string esperado)
    {
        var json = JsonSerializer.Serialize(valor, Opciones);

        Assert.Equal(esperado, json);
    }

    [Fact]
    public void Escribe_con_escritor_directo_el_valor_entero_de_la_estrategia()
    {
        foreach (var (valor, esperado) in new[]
        {
            (EstrategiaDeGeneracion.Aleatoria, "0"),
            (EstrategiaDeGeneracion.EquilibradaPorNivelCalorico, "1"),
        })
        {
            using var stream = new MemoryStream();
            using var escritor = new Utf8JsonWriter(stream);
            new ConversorDeEstrategiaDeGeneracion().Write(escritor, valor, Opciones);
            escritor.Flush();

            Assert.Equal(esperado, System.Text.Encoding.UTF8.GetString(stream.ToArray()));
        }
    }

    private static EstrategiaDeGeneracion LeeConLector(string json)
    {
        var lector = new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(json));
        if (!lector.Read())
        {
            throw new InvalidOperationException("El JSON no contiene tokens.");
        }

        return new ConversorDeEstrategiaDeGeneracion().Read(ref lector, typeof(EstrategiaDeGeneracion), Opciones);
    }
}
