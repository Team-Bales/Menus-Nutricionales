using Menus.Application.Catalogo.Fichas;
using Menus.Application.Comun;
using Menus.Application.GestionDeMenus.ConfeccionarMenuManual;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;
using Microsoft.Extensions.Logging.Abstractions;

namespace Menus.Application.Tests.GestionDeMenus;

/// <summary>Pruebas del evaluador de compatibilidad usado solo por ConfeccionarMenuManual (#393).</summary>
public sealed class EvaluadorDeCompatibilidadMenuTests
{
    private readonly BancoDeDietasFalso _dietasBanco = new();
    private readonly BancoFalso _itemsBanco = new();
    private readonly AlmacenDeFichasFalso _fichas = new();

    private EvaluadorDeCompatibilidadMenu Evaluador() => new(
        _dietasBanco.DietasRepo, _itemsBanco.ItemsRepo, _fichas,
        NullLogger<EvaluadorDeCompatibilidadMenu>.Instance);

    [Fact]
    public async Task Sin_problemas_no_devuelve_advertencias()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _fichas.Fichas[item.Id] = new FichaNutricionalDto(
            item.Id, "Alimento", "simple",
            new PorcionDeReferenciaDto(100, "g"), null, null, [], null, null, DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Empty(advertencias);
    }

    [Fact]
    public async Task Un_item_de_un_grupo_prohibido_advierte_pero_no_bloquea()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        dieta.AgregarGrupo(BancoDeDietasFalso.GrupoFrutas, TipoCobertura.Restringido);
        var prohibido = _itemsBanco.Agregar("Manzana", grupo: BancoDeDietasFalso.GrupoFrutas);
        _fichas.Fichas[prohibido.Id] = new FichaNutricionalDto(
            prohibido.Id, "Alimento", "simple",
            new PorcionDeReferenciaDto(100, "g"), null, null, [], null, null, DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(dieta, [prohibido], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("prohibido", advertencias[0]);
    }

    [Fact]
    public async Task Un_plato_con_ingrediente_de_grupo_prohibido_advierte()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        dieta.AgregarGrupo(BancoDeDietasFalso.GrupoFrutas, TipoCobertura.Restringido);
        var ingredienteProhibido = _itemsBanco.Agregar("Manzana", grupo: BancoDeDietasFalso.GrupoFrutas);
        var plato = _itemsBanco.AgregarPlato("Guiso de manzana", ingredienteProhibido);
        _fichas.Fichas[plato.Id] = new FichaNutricionalDto(
            plato.Id, "Plato", "compuesto",
            new PorcionDeReferenciaDto(100, "g"), null, null, [], null,
            [new IngredienteDeFichaDto(ingredienteProhibido.Id, "Manzana", null)], DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(
            dieta, [plato], new Dictionary<Guid, IReadOnlyList<Guid>> { [plato.Id] = [ingredienteProhibido.Id] },
            CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("prohibido", advertencias[0]);
    }

    [Fact]
    public async Task Un_plato_con_ingredientes_de_grupos_permitidos_o_desconocidos_no_advierte()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        dieta.AgregarGrupo(BancoDeDietasFalso.GrupoFrutas, TipoCobertura.Restringido);
        var permitido = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        var plato = _itemsBanco.AgregarPlato("Arroz hervido", permitido);
        _fichas.Fichas[plato.Id] = new FichaNutricionalDto(
            plato.Id, "Plato", "compuesto",
            new PorcionDeReferenciaDto(100, "g"), null, null, [], null,
            [new IngredienteDeFichaDto(permitido.Id, "Arroz", null)], DateTime.UtcNow);

        // Uno de los ingredientes ya no existe en el catálogo: se ignora, no es un error.
        var advertencias = await Evaluador().EvaluarAsync(
            dieta, [plato], new Dictionary<Guid, IReadOnlyList<Guid>> { [plato.Id] = [permitido.Id, Guid.NewGuid()] },
            CancellationToken.None);

        Assert.Empty(advertencias);
    }

    [Fact]
    public async Task Una_ficha_sin_ningun_dato_de_composicion_advierte_incompleta()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _fichas.Fichas[item.Id] = new FichaNutricionalDto(
            item.Id, "Alimento", "simple", null, null, null, [], null, null, DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("incompleta", advertencias[0]);
    }

    [Fact]
    public async Task Un_plato_con_ficha_sin_ingredientes_advierte_incompleta_aunque_tenga_otros_datos()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var plato = _itemsBanco.AgregarPlato("Guiso");
        _fichas.Fichas[plato.Id] = new FichaNutricionalDto(
            plato.Id, "Plato", "compuesto",
            new PorcionDeReferenciaDto(100, "g"), null, null, [], null, [], DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(
            dieta, [plato], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("incompleta", advertencias[0]);
    }

    [Fact]
    public async Task Una_ficha_ausente_advierte_compatibilidad_desconocida()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);

        var advertencias = await Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("Sin ficha nutricional", advertencias[0]);
        Assert.Contains("desconocida", advertencias[0]);
    }

    [Fact]
    public async Task Una_ficha_con_alergones_nulos_advierte_compatibilidad_desconocida()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _fichas.Fichas[item.Id] = new FichaNutricionalDto(
            item.Id, "Alimento", "simple", null, null, null, null, null, null, DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("no registra alérgenos", advertencias[0]);
        Assert.Contains("desconocida", advertencias[0]);
    }

    [Fact]
    public async Task Una_ficha_con_alergones_vacios_no_advierte()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _fichas.Fichas[item.Id] = new FichaNutricionalDto(
            item.Id, "Alimento", "simple",
            new PorcionDeReferenciaDto(100, "g"), null, null, [], null, null, DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Empty(advertencias);
    }

    [Fact]
    public async Task Una_ficha_incompleta_advierte_compatibilidad_desconocida()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var plato = _itemsBanco.AgregarPlato("Guiso");
        _fichas.Fichas[plato.Id] = new FichaNutricionalDto(
            plato.Id, "Plato", "compuesto", null, null, null, [], null, null, DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(
            dieta, [plato], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("incompleta", advertencias[0]);
        Assert.Contains("desconocida", advertencias[0]);
    }

    [Fact]
    public async Task Un_fallo_de_lectura_de_la_ficha_degrada_a_advertencia_y_no_a_500()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _fichas.Error = new ServicioNoDisponibleException("Mongo no disponible");

        var advertencias = await Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("desconocida", advertencias[0]);
    }

    [Fact]
    public async Task OperationCanceledException_no_se_captura_y_se_propaga()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _fichas.Error = new OperationCanceledException();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None));
    }

    [Fact]
    public async Task Una_dieta_con_restricciones_deja_la_compatibilidad_alergica_indeterminada()
    {
        var dieta = _dietasBanco.Agregar("Dieta renal");
        dieta.AgregarRestriccion(BancoDeDietasFalso.RestriccionSinGluten);
        var item = _itemsBanco.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _fichas.Fichas[item.Id] = new FichaNutricionalDto(
            item.Id, "Alimento", "simple",
            new PorcionDeReferenciaDto(100, "g"), null, null, [], null, null, DateTime.UtcNow);

        var advertencias = await Evaluador().EvaluarAsync(dieta, [item], new Dictionary<Guid, IReadOnlyList<Guid>>(), CancellationToken.None);

        Assert.Single(advertencias);
        Assert.Contains("alérgica", advertencias[0]);
        Assert.Contains("no puede determinarse", advertencias[0]);
    }

    private sealed class AlmacenDeFichasFalso : IAlmacenDeFichas
    {
        public Dictionary<Guid, FichaNutricionalDto?> Fichas { get; } = [];
        public Exception? Error { get; set; }

        public Task<FichaNutricionalDto?> ObtenerAsync(
            ClaseDeItem clase, Guid itemId, CancellationToken ct)
        {
            if (Error is not null)
            {
                throw Error;
            }

            return Task.FromResult(Fichas.GetValueOrDefault(itemId));
        }

        public Task GuardarAsync(FichaNutricionalDto ficha, CancellationToken ct) => Task.CompletedTask;
    }
}
