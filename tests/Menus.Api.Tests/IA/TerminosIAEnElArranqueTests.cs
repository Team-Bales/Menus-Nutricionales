using Microsoft.Extensions.Options;

namespace Menus.Api.Tests.IA;

/// <summary>
/// El arranque de la API con la IA habilitada (#333, contrato de IA §8.1): un proveedor externo sin los términos
/// aceptados no arranca, y el error dice qué falta; con los términos, o con Ollama local, arranca.
/// </summary>
public sealed class TerminosIAEnElArranqueTests
{
    private static readonly (string, string)[] Externo =
        [("IA:Habilitada", "true"), ("IA:Model", "modelo"), ("IA:BaseUrl", "https://api.proveedor.test/v1")];

    private static readonly (string, string)[] TerminosCompletos =
    [
        ("IA:Terminos:Version", "1"),
        ("IA:Terminos:AceptadoPor", "Responsable del despliegue"),
        ("IA:Terminos:Fecha", "2026-11-28"),
        ("IA:Terminos:RetencionDesactivada", "true"),
    ];

    [Fact]
    public void Un_proveedor_externo_sin_terminos_no_arranca_y_dice_que_falta()
    {
        using var api = ApiEnMemoria.Crear(ajustes: Externo);

        var error = Assert.Throws<OptionsValidationException>(() => api.CreateClient());

        Assert.Contains("Falta: IA:Terminos:Version=1, IA:Terminos:AceptadoPor, IA:Terminos:Fecha", error.Message);
    }

    [Fact]
    public void Si_falta_solo_la_fecha_el_error_nombra_solo_la_fecha()
    {
        using var api = ApiEnMemoria.Crear(ajustes: [.. Externo, .. TerminosCompletos.Where(t => t.Item1 != "IA:Terminos:Fecha")]);

        var error = Assert.Throws<OptionsValidationException>(() => api.CreateClient());

        Assert.Contains("Falta: IA:Terminos:Fecha.", error.Message);
        Assert.DoesNotContain("AceptadoPor", error.Message);
    }

    [Fact]
    public void Un_proveedor_externo_con_los_terminos_arranca()
    {
        using var api = ApiEnMemoria.Crear(ajustes: [.. Externo, .. TerminosCompletos]);

        using var cliente = api.CreateClient();

        Assert.NotNull(cliente);
    }

    [Fact]
    public void Ollama_local_arranca_sin_terminos()
    {
        using var api = ApiEnMemoria.Crear(ajustes: [("IA:Habilitada", "true"), ("IA:Model", "modelo"), ("IA:BaseUrl", "http://localhost:11434/v1")]);

        using var cliente = api.CreateClient();

        Assert.NotNull(cliente);
    }
}
