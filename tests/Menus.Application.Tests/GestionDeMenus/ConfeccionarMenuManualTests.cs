using Menus.Application.Catalogo.Fichas;
using Menus.Application.Comun;
using Menus.Application.GestionDeMenus.ConfeccionarMenuManual;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;
using Moq;

namespace Menus.Application.Tests.GestionDeMenus;

/// <summary>Pruebas del caso de uso ConfeccionarMenuManual (#393).</summary>
public sealed class ConfeccionarMenuManualTests
{
    private readonly BancoDeDietasFalso _banco = new();
    private readonly BancoFalso _items = new();
    private readonly EvaluadorFalso _evaluador = new();

    private ConfeccionarMenuManualHandler Handler(Guid? actor = null) => new(
        _banco.DietasRepo, _banco.NutricionistasRepo, _items.ItemsRepo, _banco.MenusRepo,
        _items.PlatosRepo, _banco.UnidadDeTrabajo, new ActorFalso(actor ?? Guid.Empty), _evaluador);

    private static ConfeccionarMenuManualCommand NuevoComando(Guid dietaId, params Guid[] itemIds) => new(
        dietaId, itemIds, null);

    private static ConfeccionarMenuManualCommand ConReemplazo(Guid dietaId, Guid itemId, Guid menuRechazadoId) => new(
        dietaId, [itemId], menuRechazadoId);

    private Guid UnNutricionistaAutorizado(Guid dietaId) => _banco.AgregarNutricionista(dietaId).Id;

    [Fact]
    public async Task Confecciona_un_menu_manual_con_los_items_elegidos_y_confirma_una_vez()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var item1 = _items.Agregar("Arroz", tipo: TipoPreparacion.Entrante.Id);
        var item2 = _items.Agregar("Pollo", tipo: TipoPreparacion.PlatoFuerte.Id);
        _evaluador.Advertencias = ["Advertencia de prueba"];

        var creado = await Handler(nutricionista).HandleAsync(NuevoComando(dieta.Id, item1.Id, item2.Id), CancellationToken.None);

        var menu = Assert.Single(_banco.Menus);
        Assert.Equal(creado.Id, menu.Id);
        Assert.Equal(dieta.Id, menu.DietaId);
        Assert.Equal(nutricionista, menu.NutricionistaCreadorId);
        Assert.False(menu.EsAutomatico);
        Assert.Equal(2, menu.CantidadTotalAlimentos);
        Assert.Equal([item1.Id, item2.Id], menu.Items.Select(i => i.ItemId));
        var distribucion = menu.Distribucion.AsReadOnly().ToDictionary(d => d.TipoPreparacionId, d => d.Valor);
        Assert.Equal(0.5m, distribucion[item1.TipoPreparacionId]);
        Assert.Equal(0.5m, distribucion[item2.TipoPreparacionId]);
        Assert.Equal(new HashSet<Guid> { item1.GrupoNutricionalId, item2.GrupoNutricionalId },
            new HashSet<Guid>(menu.CoberturaGrupos.GrupoIds));
        Assert.Single(creado.Advertencias);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_plato_entrega_al_evaluador_los_ingredientes_de_su_composicion()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var arroz = _items.Agregar("Arroz");
        var pollo = _items.Agregar("Pollo");
        var plato = _items.AgregarPlato("Arroz con pollo", arroz, pollo);

        await Handler(nutricionista).HandleAsync(NuevoComando(dieta.Id, plato.Id), CancellationToken.None);

        Assert.Equal([arroz.Id, pollo.Id], _evaluador.IngredientesRecibidos[plato.Id]);
        Assert.Equal(1, Assert.Single(_banco.Menus).CantidadTotalAlimentos);
    }

    [Fact]
    public async Task Un_plato_que_ya_no_se_puede_leer_con_ingredientes_se_evalua_sin_ellos()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var plato = _items.AgregarPlato("Guiso", _items.Agregar("Arroz"));
        var platos = new Mock<IPlatoRepository>();
        platos.Setup(r => r.GetConIngredientesAsync(plato.Id, It.IsAny<CancellationToken>())).ReturnsAsync((Plato?)null);
        var handler = new ConfeccionarMenuManualHandler(
            _banco.DietasRepo, _banco.NutricionistasRepo, _items.ItemsRepo, _banco.MenusRepo,
            platos.Object, _banco.UnidadDeTrabajo, new ActorFalso(nutricionista), _evaluador);

        await handler.HandleAsync(NuevoComando(dieta.Id, plato.Id), CancellationToken.None);

        Assert.Empty(_evaluador.IngredientesRecibidos[plato.Id]);
        Assert.Single(_banco.Menus);
    }

    [Fact]
    public async Task Una_dieta_que_no_existe_es_404()
    {
        var nutricionista = UnNutricionistaAutorizado(_banco.Agregar("Dieta renal").Id);

        var error = await Assert.ThrowsAsync<NoEncontradoException>(
            () => Handler(nutricionista).HandleAsync(NuevoComando(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("dieta", error.Recurso);
        Assert.Empty(_banco.Menus);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_item_que_no_existe_es_404_y_no_se_persiste_nada()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var existente = _items.Agregar("Arroz");

        var error = await Assert.ThrowsAsync<NoEncontradoException>(
            () => Handler(nutricionista).HandleAsync(
                NuevoComando(dieta.Id, existente.Id, Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("ítem", error.Recurso);
        Assert.Empty(_banco.Menus);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_nutricionista_no_autorizado_para_la_dieta_no_puede_confeccionar_el_menu_RS03()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var otraDieta = _banco.Agregar("Dieta blanda");
        var nutricionista = _banco.AgregarNutricionista(otraDieta.Id);

        var error = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => Handler(nutricionista.Id).HandleAsync(
                NuevoComando(dieta.Id, _items.Agregar("Arroz").Id), CancellationToken.None));

        Assert.Equal("RS-03", error.Regla);
        Assert.Empty(_banco.Menus);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_actor_que_no_es_un_nutricionista_existente_es_404()
    {
        var dieta = _banco.Agregar("Dieta renal");

        var error = await Assert.ThrowsAsync<NoEncontradoException>(
            () => Handler(Guid.NewGuid()).HandleAsync(NuevoComando(dieta.Id, _items.Agregar("Arroz").Id), CancellationToken.None));

        Assert.Equal("nutricionista", error.Recurso);
    }

    [Fact]
    public async Task Un_item_prohibido_advierte_y_no_bloquea_la_creacion()
    {
        var dieta = _banco.Agregar("Dieta renal");
        dieta.AgregarGrupo(BancoDeDietasFalso.GrupoFrutas, TipoCobertura.Restringido);
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var prohibido = _items.Agregar("Manzana", grupo: BancoDeDietasFalso.GrupoFrutas);
        var compatible = _items.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _evaluador.Advertencias = ["El grupo de Manzana est\u00e1 prohibido"];

        var creado = await Handler(nutricionista).HandleAsync(
            NuevoComando(dieta.Id, prohibido.Id, compatible.Id), CancellationToken.None);

        var menu = Assert.Single(_banco.Menus);
        Assert.Equal(creado.Id, menu.Id);
        Assert.Single(creado.Advertencias);
        Assert.Contains("prohibido", creado.Advertencias[0]);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_menu_rechazado_vincula_al_menu_nuevo_en_la_misma_unidad_de_trabajo()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var item = _items.Agregar("Arroz");
        var creador = Guid.NewGuid();
        var jefe = Guid.NewGuid();
        var menuRechazado = new Menu(
            Guid.NewGuid(), dieta.Id, creador, DateTime.UtcNow.AddDays(-1), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]);
        menuRechazado.Rechazar(jefe, DateTime.UtcNow, "No sirve");
        _banco.Menus.Add(menuRechazado);

        var creado = await Handler(nutricionista).HandleAsync(
            ConReemplazo(dieta.Id, item.Id, menuRechazado.Id), CancellationToken.None);

        var menu = _banco.Menus.Single(m => m.Id != menuRechazado.Id);
        Assert.Equal(menuRechazado.Id, menu.ValidacionOrigenId);
        Assert.True(menu.EsPendiente);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_menu_rechazado_que_no_existe_es_404_y_no_se_persiste()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var item = _items.Agregar("Arroz");

        var error = await Assert.ThrowsAsync<NoEncontradoException>(
            () => Handler(nutricionista).HandleAsync(
                ConReemplazo(dieta.Id, item.Id, Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("menú", error.Recurso);
        Assert.Empty(_banco.Menus);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task No_se_persiste_nada_si_el_vinculo_de_reemplazo_no_es_valido_RS17()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var item = _items.Agregar("Arroz");
        var aprobado = new Menu(
            Guid.NewGuid(), dieta.Id, Guid.NewGuid(), DateTime.UtcNow.AddDays(-1), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]);
        aprobado.Aprobar(Guid.NewGuid(), DateTime.UtcNow, "Bien");
        _banco.Menus.Add(aprobado);

        var error = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => Handler(nutricionista).HandleAsync(
                ConReemplazo(dieta.Id, item.Id, aprobado.Id), CancellationToken.None));

        Assert.DoesNotContain(_banco.Menus, m => m.DietaId == dieta.Id && m.Id != aprobado.Id);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task OperationCanceledException_del_evaluador_se_propaga()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var item = _items.Agregar("Arroz");
        _evaluador.Error = new OperationCanceledException();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Handler(nutricionista).HandleAsync(
                NuevoComando(dieta.Id, item.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Otro_error_del_evaluador_se_degrada_a_advertencia_y_no_bloquea()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var item = _items.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _evaluador.Error = new InvalidOperationException("Mongo caído");

        var creado = await Handler(nutricionista).HandleAsync(
            NuevoComando(dieta.Id, item.Id), CancellationToken.None);

        var menu = Assert.Single(_banco.Menus);
        Assert.Equal(creado.Id, menu.Id);
        Assert.Single(creado.Advertencias);
        Assert.Contains("Error:", creado.Advertencias[0]);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Ficha_incompleta_alimento_sin_nada_advierte()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var item = _items.Agregar("Arroz", grupo: BancoDeDietasFalso.GrupoCereales);
        _evaluador.Advertencias = ["\"Arroz\" tiene la ficha nutricional incompleta: compatibilidad desconocida."];

        var creado = await Handler(nutricionista).HandleAsync(
            NuevoComando(dieta.Id, item.Id), CancellationToken.None);

        var menu = Assert.Single(_banco.Menus);
        Assert.Equal(creado.Id, menu.Id);
        Assert.Single(creado.Advertencias);
        Assert.Contains("incompleta", creado.Advertencias[0]);
    }

    private sealed class EvaluadorFalso : ICompatibilidadEvaluador
    {
        public List<string> Advertencias { get; set; } = [];
        public Exception? Error { get; set; }
        public IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> IngredientesRecibidos { get; private set; } = new Dictionary<Guid, IReadOnlyList<Guid>>();

        public Task<IReadOnlyList<string>> EvaluarAsync(
            Dieta dieta,
            IReadOnlyList<ItemAlimentario> items,
            IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> ingredientesPorPlato,
            CancellationToken ct)
        {
            IngredientesRecibidos = ingredientesPorPlato;
            if (Error is OperationCanceledException)
            {
                throw Error;
            }
            if (Error is not null)
            {
                Advertencias.Add($"Error: {Error.Message}");
            }

            return Task.FromResult<IReadOnlyList<string>>(Advertencias);
        }
    }


    [Fact]
    public async Task La_confeccion_manual_admite_mas_de_50_items()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = UnNutricionistaAutorizado(dieta.Id);
        var ids = Enumerable.Range(1, 55)
            .Select(i => _items.Agregar($"Alimento {i}").Id)
            .ToArray();

        var creado = await Handler(nutricionista).HandleAsync(NuevoComando(dieta.Id, ids), CancellationToken.None);

        var menu = Assert.Single(_banco.Menus);
        Assert.Equal(55, menu.CantidadTotalAlimentos);
        Assert.Equal(55, menu.Items.Count);
        Assert.Equal(creado.Id, menu.Id);
    }
}
