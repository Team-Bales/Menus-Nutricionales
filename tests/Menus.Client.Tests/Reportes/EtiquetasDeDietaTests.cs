using Menus.Client.Reportes;

namespace Menus.Client.Tests.Reportes;

/// <summary>
/// Pruebas de <see cref="EtiquetasDeDieta"/>: en C5 cada dieta se identifica por su id; si dos comparten nombre, la
/// etiqueta lleva el id corto para no mezclarlas (#472).
/// </summary>
public sealed class EtiquetasDeDietaTests
{
    private static readonly Guid Una = Guid.Parse("a1b2c3d4-0000-0000-0000-000000000001");
    private static readonly Guid Otra = Guid.Parse("e5f6a7b8-0000-0000-0000-000000000002");
    private static readonly Guid Tercera = Guid.Parse("99999999-0000-0000-0000-000000000003");

    [Fact]
    public void Con_nombres_distintos_la_etiqueta_es_el_nombre()
    {
        var etiquetas = EtiquetasDeDieta.Crear([(Una, "Hiposódica"), (Otra, "Blanda")]);

        Assert.Equal("Hiposódica", etiquetas[Una]);
        Assert.Equal("Blanda", etiquetas[Otra]);
    }

    [Fact]
    public void Con_el_mismo_nombre_la_etiqueta_lleva_el_id_corto()
    {
        var etiquetas = EtiquetasDeDieta.Crear([(Una, "Hiposódica"), (Otra, "Hiposódica"), (Tercera, "Blanda")]);

        Assert.Equal("Hiposódica (a1b2c3d4)", etiquetas[Una]);
        Assert.Equal("Hiposódica (e5f6a7b8)", etiquetas[Otra]);
        Assert.Equal("Blanda", etiquetas[Tercera]);
    }

    [Fact]
    public void La_misma_dieta_repetida_no_cuenta_como_nombre_repetido()
    {
        var etiquetas = EtiquetasDeDieta.Crear([(Una, "Hiposódica"), (Una, "Hiposódica")]);

        Assert.Equal("Hiposódica", Assert.Single(etiquetas).Value);
    }

    [Fact]
    public void Los_nombres_se_comparan_sin_distinguir_mayusculas()
    {
        var etiquetas = EtiquetasDeDieta.Crear([(Una, "Hiposódica"), (Otra, "hiposódica")]);

        Assert.Equal("Hiposódica (a1b2c3d4)", etiquetas[Una]);
        Assert.Equal("hiposódica (e5f6a7b8)", etiquetas[Otra]);
    }
}
