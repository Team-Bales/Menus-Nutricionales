using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Menus.Application.IA;
using Menus.Application.IA.Proveedores;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Application.Tests.Catalogo.Nomencladores;
using Menus.Application.Tests.Valoraciones;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas de los proveedores de contexto <c>menu</c> y <c>dieta</c> (#382) con datos conocidos, su prueba de
/// privacidad (contrato de IA, §5.4), la regla de la dieta rara compartida con <c>valoracion</c> (§5.2) y que cada
/// número del resumen esté en las cifras (§6).
/// </summary>
public sealed partial class ProveedoresDeMenuYDietaTests
{
    private const string NombreDelPaciente = "Juan Pérez Gómez";
    private const int EdadDelPaciente = 83;
    private const string Dieta = "Hiposódica Rarísima";

    private static readonly DateOnly Hoy = new(2026, 11, 22);

    private readonly BancoDeDietasFalso _banco = new();
    private readonly BancoFalso _catalogo = new();
    private readonly BancoDeNomencladoresFalso _nomencladores = new();
    private readonly ValoracionesFalsas _valoraciones;
    private readonly ConteoFalso _conteo = new() { Pacientes = 12 };

    private readonly Guid _pacienteId = Guid.NewGuid();
    private readonly Guid _salaId = Guid.NewGuid();
    private readonly ValoracionNutricional _valoracion;

    public ProveedoresDeMenuYDietaTests()
    {
        _valoraciones = new ValoracionesFalsas(_banco);

        var cereales = Grupo(BancoFalso.GrupoCereales, "Cereales");
        var frutas = Grupo(Guid.NewGuid(), "Frutas");
        var carnes = Grupo(Guid.NewGuid(), "Carnes");
        var lacteos = Grupo(Guid.NewGuid(), "Lácteos");
        var azucares = Grupo(Guid.NewGuid(), "Azúcares");
        var sinLactosa = _nomencladores.AgregarRestriccion("Sin lactosa");

        var dieta = _banco.Agregar(Dieta, grupoRequerido: cereales);
        dieta.AgregarGrupo(azucares, TipoCobertura.Restringido);
        dieta.AgregarRestriccion(sinLactosa.Id);
        _banco.GruposExcluidosPorRestriccion[sinLactosa.Id] = [lacteos];

        var arroz = _catalogo.Agregar("Arroz blanco", NivelCalorico.Medio.Id, TipoPreparacion.PlatoFuerte.Id, cereales);
        var manzana = _catalogo.Agregar("Manzana", NivelCalorico.Bajo.Id, TipoPreparacion.Postre.Id, frutas);
        var pollo = new Plato(Guid.NewGuid(), "Pollo asado", carnes, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Alto.Id, BancoFalso.Descriptor);
        _catalogo.Items.Add(pollo);

        _catalogo.Agregar("Pan", NivelCalorico.Medio.Id, TipoPreparacion.Entrante.Id, cereales);
        _catalogo.Agregar("Leche", NivelCalorico.Bajo.Id, TipoPreparacion.Bebida.Id, lacteos);
        _catalogo.Agregar("Dulce de leche", NivelCalorico.Alto.Id, TipoPreparacion.Postre.Id, azucares);

        var menu = new Menu(
            Guid.NewGuid(), dieta.Id, Guid.NewGuid(), Hoy.AddDays(-10).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 4, true,
            [(TipoPreparacion.PlatoFuerte.Id, 0.5m), (TipoPreparacion.Postre.Id, 0.5m)], [cereales, frutas]);
        foreach (var item in new ItemAlimentario[] { manzana, pollo, arroz })
        {
            menu.AgregarItem(item.Id);
        }

        _banco.Menus.Add(menu);
        _valoracion = Valorar(menu);
    }

    // ---- menu ----

    [Fact]
    public async Task Menu_describe_la_composicion_con_la_distribucion_declarada_y_real()
    {
        var bloque = (await Menu().ConstruirAsync(Caso(), CancellationToken.None))!.Bloque!;

        Assert.Equal("menu", bloque.Fuente);
        Assert.Equal(
            "Composición del menú valorado: 3 ítems de 4 declarados. "
            + "Por tipo de preparación: Plato fuerte: 50 % declarado, 2 de 3 ítems; Postre: 50 % declarado, 1 de 3 ítems. "
            + "Por nivel calórico: Bajo 1 ítem; Medio 1 ítem; Alto 1 ítem. "
            + "Grupos cubiertos: Cereales, Frutas. "
            + "Ítems: Arroz blanco (alimento, Plato fuerte, nivel Medio, grupo Cereales); "
            + "Pollo asado (plato, Plato fuerte, nivel Alto, grupo Carnes); "
            + "Manzana (alimento, Postre, nivel Bajo, grupo Frutas).",
            bloque.Resumen);
        Assert.Equal(50, bloque.Cifras["menu.tipo.Plato fuerte.declarado"]);
        Assert.Equal(2, bloque.Cifras["menu.tipo.Plato fuerte.items"]);
        Assert.Equal(4, bloque.Cifras["menu.declarados"]);
    }

    [Fact]
    public async Task Menu_incluye_un_tipo_con_items_aunque_no_este_declarado()
    {
        var bebida = _catalogo.Agregar("Jugo", NivelCalorico.Bajo.Id, TipoPreparacion.Bebida.Id, BancoFalso.GrupoCereales);
        var menu = _banco.Menus[0];
        var otro = new Menu(
            Guid.NewGuid(), menu.DietaId, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoFalso.GrupoCereales]);
        otro.AgregarItem(bebida.Id);
        _banco.Menus.Add(otro);

        var bloque = (await Menu().ConstruirAsync(Caso(Valorar(otro)), CancellationToken.None))!.Bloque!;

        Assert.Contains(
            "Por tipo de preparación: Plato fuerte: 100 % declarado, 0 de 1 ítem; Bebida: sin proporción declarada, 1 de 1 ítem.",
            bloque.Resumen);
    }

    [Fact]
    public async Task Menu_sin_items_devuelve_null()
    {
        var vacio = new Menu(
            Guid.NewGuid(), _banco.Menus[0].DietaId, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoFalso.GrupoCereales]);
        _banco.Menus.Add(vacio);

        Assert.Null(await Menu().ConstruirAsync(Caso(Valorar(vacio)), CancellationToken.None));
    }

    // ---- menu: bordes adicionales ----

    [Fact]
    public async Task Menu_con_catalogo_vacio_devuelve_null()
    {
        var catalogoVacio = new BancoFalso();
        var proveedor = new ProveedorDeMenu(_valoraciones, _banco.MenusRepo, catalogoVacio.ItemsRepo, _nomencladores.GruposRepo);

        Assert.Null(await proveedor.ConstruirAsync(Caso(), CancellationToken.None));
    }

    [Fact]
    public async Task Menu_con_tipo_preparacion_existente_usa_nombre_correcto()
    {
        var tipoEntrante = TipoPreparacion.Entrante.Id;
        var item = _catalogo.Agregar("Item entrante", NivelCalorico.Medio.Id, tipoEntrante, BancoFalso.GrupoCereales);
        var menu = _banco.Menus[0];
        menu.AgregarItem(item.Id);
        var valoracion = Valorar(menu);

        var bloque = (await Menu().ConstruirAsync(Caso(valoracion), CancellationToken.None))!.Bloque!;

        Assert.Contains("Entrante", bloque.Resumen);
    }

    [Fact]
    public async Task Menu_con_nivel_calorico_existente_usa_nombre_correcto()
    {
        var item = _catalogo.Agregar("Item alto", NivelCalorico.Alto.Id, TipoPreparacion.PlatoFuerte.Id, BancoFalso.GrupoCereales);
        var menu = _banco.Menus[0];
        menu.AgregarItem(item.Id);
        var valoracion = Valorar(menu);

        var bloque = (await Menu().ConstruirAsync(Caso(valoracion), CancellationToken.None))!.Bloque!;

        Assert.Contains("nivel Alto", bloque.Resumen);
    }

    [Fact]
    public async Task Menu_con_grupo_nutricional_existente_usa_nombre_correcto()
    {
        var grupoFrutas = Grupo(Guid.NewGuid(), "Frutas");
        var item = _catalogo.Agregar("Item frutas", NivelCalorico.Medio.Id, TipoPreparacion.PlatoFuerte.Id, grupoFrutas);
        var menu = _banco.Menus[0];
        menu.AgregarItem(item.Id);
        var valoracion = Valorar(menu);

        var bloque = (await Menu().ConstruirAsync(Caso(valoracion), CancellationToken.None))!.Bloque!;

        Assert.Contains("grupo Frutas", bloque.Resumen);
    }

    [Fact]
    public async Task Menu_ordena_tipos_segun_nomenclador()
    {
        var bloque = (await Menu().ConstruirAsync(Caso(), CancellationToken.None))!.Bloque!;

        var idxPlatoFuerte = bloque.Resumen.IndexOf("Plato fuerte", StringComparison.Ordinal);
        var idxPostre = bloque.Resumen.IndexOf("Postre", StringComparison.Ordinal);
        Assert.True(idxPlatoFuerte < idxPostre);
    }

    // ---- dieta ----

    [Fact]
    public async Task Dieta_describe_la_definicion_y_los_compatibles_por_nivel()
    {
        var resultado = (await Dieta_().ConstruirAsync(Caso(), CancellationToken.None))!;

        var bloque = resultado.Bloque!;
        Assert.Equal("dieta", bloque.Fuente);
        Assert.Equal(
            "Definición de la dieta del menú. Grupos requeridos: Cereales. Restricciones alimentarias: Sin lactosa. "
            + "Grupos que no puede tener (restringidos o excluidos por sus restricciones): Azúcares, Lácteos. "
            + "Ítems del banco compatibles con la dieta, por nivel calórico: Bajo 1 ítem; Medio 2 ítems; Alto 1 ítem.",
            bloque.Resumen);
        Assert.Equal(2, bloque.Cifras["dieta.compatibles.Medio"]);
        Assert.Empty(resultado.Advertencias);

        Assert.Equal((Dieta, 65, (int?)null), Assert.Single(_conteo.Consultas));
    }

    [Fact]
    public async Task Dieta_rara_y_sin_consentimiento_no_da_bloque_y_avisa_como_valoracion()
    {
        _conteo.Pacientes = 2;

        var dieta = (await Dieta_().ConstruirAsync(Caso(), CancellationToken.None))!;
        var valoracion = (await Valoracion().ConstruirAsync(Caso(), CancellationToken.None))!;

        Assert.Null(dieta.Bloque);
        Assert.Equal("Se generalizó información clínica poco frecuente por privacidad.", Assert.Single(dieta.Advertencias));

        Assert.Contains("dato clínico no detallado por privacidad", valoracion.Bloque!.Resumen);
        Assert.Equal(dieta.Advertencias, valoracion.Advertencias);
    }

    [Fact]
    public async Task Dieta_rara_con_consentimiento_da_el_bloque()
    {
        _conteo.Pacientes = 1;

        var resultado = (await Dieta_().ConstruirAsync(Caso(EstadoConsentimientoIA.Si), CancellationToken.None))!;

        Assert.NotNull(resultado.Bloque);
        Assert.Empty(resultado.Advertencias);
    }

    [Fact]
    public async Task Dieta_cuyo_paciente_no_esta_en_el_caso_lanza()
    {
        var ajeno = new PacienteSnapshot { Id = Guid.NewGuid(), Nombre = "Otra Persona", Edad = 50, SalaId = Guid.NewGuid() };
        var caso = new ContextoDeCaso([ajeno], Hoy, valoracionId: _valoracion.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Dieta_().ConstruirAsync(caso, CancellationToken.None));
    }

    // ---- casos límite ----

    [Fact]
    public void Cada_proveedor_declara_su_fuente()
    {
        Assert.Equal("menu", Menu().Fuente);
        Assert.Equal("dieta", Dieta_().Fuente);
    }

    [Fact]
    public async Task Menu_cuyos_items_no_estan_en_el_catalogo_devuelve_null()
    {
        var huerfano = new Menu(
            Guid.NewGuid(), _banco.Menus[0].DietaId, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoFalso.GrupoCereales]);
        huerfano.AgregarItem(Guid.NewGuid());
        _banco.Menus.Add(huerfano);

        Assert.Null(await Menu().ConstruirAsync(Caso(Valorar(huerfano)), CancellationToken.None));
    }

    [Fact]
    public async Task Menu_nombra_sin_inventar_un_grupo_que_no_esta_en_el_catalogo()
    {
        var raro = _catalogo.Agregar("Ítem raro", NivelCalorico.Bajo.Id, TipoPreparacion.Postre.Id, grupo: Guid.NewGuid());
        var menu = new Menu(
            Guid.NewGuid(), _banco.Menus[0].DietaId, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 2, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoFalso.GrupoCereales]);
        menu.AgregarItem(raro.Id);
        menu.AgregarItem(_catalogo.Items.OfType<Alimento>().Single(a => a.Nombre == "Arroz blanco").Id);
        _banco.Menus.Add(menu);

        var bloque = (await Menu().ConstruirAsync(Caso(Valorar(menu)), CancellationToken.None))!.Bloque!;

        Assert.EndsWith(
            "Ítems: Arroz blanco (alimento, Plato fuerte, nivel Medio, grupo Cereales); "
            + "Ítem raro (alimento, Postre, nivel Bajo, sin grupo).",
            bloque.Resumen);
        Assert.DoesNotContain("grupo grupo sin nombre", bloque.Resumen);
        Assert.EndsWith("sin grupo).", bloque.Resumen);
    }

    [Fact]
    public async Task Menu_con_grupo_ausente_cumple_invariante_cifras()
    {
        var raro = _catalogo.Agregar("Ítem raro", NivelCalorico.Bajo.Id, TipoPreparacion.Postre.Id, grupo: Guid.NewGuid());
        var menu = new Menu(
            Guid.NewGuid(), _banco.Menus[0].DietaId, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 2, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoFalso.GrupoCereales]);
        menu.AgregarItem(raro.Id);
        menu.AgregarItem(_catalogo.Items.OfType<Alimento>().Single(a => a.Nombre == "Arroz blanco").Id);
        _banco.Menus.Add(menu);

        var bloque = (await Menu().ConstruirAsync(Caso(Valorar(menu)), CancellationToken.None))!.Bloque!;
        AssertInvarianteCifras(bloque);
    }

    [Fact]
    public async Task Dieta_simple_cumple_invariante_cifras()
    {
        var simple = _banco.Agregar("Dieta simple", grupoRequerido: BancoFalso.GrupoCereales);
        var menu = new Menu(
            Guid.NewGuid(), simple.Id, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoFalso.GrupoCereales]);
        menu.AgregarItem(_catalogo.Items[0].Id);
        _banco.Menus.Add(menu);

        var bloque = (await Dieta_().ConstruirAsync(Caso(Valorar(menu)), CancellationToken.None))!.Bloque!;
        AssertInvarianteCifras(bloque);
    }

    [Fact]
    public async Task Dieta_sin_restricciones_ni_grupos_prohibidos_omite_esas_listas()
    {
        var simple = _banco.Agregar("Dieta simple", grupoRequerido: BancoFalso.GrupoCereales);
        var menu = new Menu(
            Guid.NewGuid(), simple.Id, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoFalso.GrupoCereales]);
        menu.AgregarItem(_catalogo.Items[0].Id);
        _banco.Menus.Add(menu);

        var bloque = (await Dieta_().ConstruirAsync(Caso(Valorar(menu)), CancellationToken.None))!.Bloque!;

        Assert.DoesNotContain("Restricciones alimentarias", bloque.Resumen);
        Assert.DoesNotContain("no puede tener", bloque.Resumen);
        Assert.StartsWith("Definición de la dieta del menú. Grupos requeridos: Cereales. Ítems del banco compatibles", bloque.Resumen);
    }

    [Fact]
    public async Task Dieta_de_un_paciente_que_no_informa_la_dieta_aplica_la_regla_igual()
    {
        _conteo.Pacientes = 2;
        var sinDietas = Paciente() with { Dietas = new Dictionary<string, string>() };
        var caso = new ContextoDeCaso([sinDietas], Hoy, valoracionId: _valoracion.Id);

        var resultado = (await Dieta_().ConstruirAsync(caso, CancellationToken.None))!;

        Assert.Null(resultado.Bloque);
        Assert.Single(resultado.Advertencias);
    }

    // ---- dieta: bordes adicionales ----

    [Fact]
    public async Task Dieta_sin_grupos_requeridos_informa_restricciones_y_compatibles()
    {
        var dietaVacia = _banco.Agregar("Vacía");
        dietaVacia.AgregarRestriccion(_nomencladores.AgregarRestriccion("Sin gluten").Id);
        var grupoOtro = Grupo(Guid.NewGuid(), "OtroGrupo");
        var menu = new Menu(
            Guid.NewGuid(), dietaVacia.Id, Guid.NewGuid(), Hoy.AddDays(-10).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [grupoOtro]);
        _banco.Menus.Add(menu);
        var valoracion = Valorar(menu);

        var resultado = (await Dieta_().ConstruirAsync(Caso(valoracion), CancellationToken.None))!;

        Assert.NotNull(resultado.Bloque);
        Assert.Contains("Restricciones alimentarias: Sin gluten.", resultado.Bloque.Resumen);
        Assert.Contains("Ítems del banco compatibles con la dieta, por nivel calórico:", resultado.Bloque.Resumen);
    }

    [Fact]
    public async Task Dieta_sin_tipo_clinico_en_snapshot_usa_dieta_como_tipo_por_defecto()
    {
        var paciente = new PacienteSnapshot
        {
            Id = _pacienteId,
            Nombre = NombreDelPaciente,
            Edad = EdadDelPaciente,
            SalaId = _salaId,
            ConsentimientoIA = EstadoConsentimientoIA.NoRegistrado,
            Dietas = new Dictionary<string, string> { [Dieta] = string.Empty }
        };
        var caso = new ContextoDeCaso([paciente], Hoy, valoracionId: _valoracion.Id, pacienteId: _pacienteId);
        _conteo.Pacientes = 2;

        var dieta = (await Dieta_().ConstruirAsync(caso, CancellationToken.None))!;
        var valoracion = (await Valoracion().ConstruirAsync(caso, CancellationToken.None))!;

        Assert.Null(dieta.Bloque);
        Assert.Equal("Se generalizó información clínica poco frecuente por privacidad.", Assert.Single(dieta.Advertencias));
        Assert.Contains("dato clínico no detallado por privacidad", valoracion.Bloque!.Resumen);
    }

    [Fact]
    public async Task Dieta_rara_sin_consentimiento_mantiene_regla_compartida_con_valoracion()
    {
        _conteo.Pacientes = 2;
        var caso = Caso();

        var dieta = (await Dieta_().ConstruirAsync(caso, CancellationToken.None))!;
        var valoracion = (await Valoracion().ConstruirAsync(caso, CancellationToken.None))!;

        Assert.Null(dieta.Bloque);
        Assert.Equal("Se generalizó información clínica poco frecuente por privacidad.", Assert.Single(dieta.Advertencias));
        Assert.Contains("dato clínico no detallado por privacidad", valoracion.Bloque!.Resumen);
        Assert.Equal(dieta.Advertencias, valoracion.Advertencias);
    }

    [Fact]
    public async Task Dieta_rara_con_consentimiento_entrega_bloque_y_valoracion_tambien()
    {
        _conteo.Pacientes = 1;
        var caso = Caso(EstadoConsentimientoIA.Si);

        var dieta = (await Dieta_().ConstruirAsync(caso, CancellationToken.None))!;
        var valoracion = (await Valoracion().ConstruirAsync(caso, CancellationToken.None))!;

        Assert.NotNull(dieta.Bloque);
        Assert.Empty(dieta.Advertencias);
        Assert.Contains($"Dieta del menú: {Dieta}.", valoracion.Bloque!.Resumen);
        Assert.Empty(valoracion.Advertencias);
    }

    // ---- comunes ----

    [Fact]
    public async Task Ningun_bloque_lleva_datos_del_paciente_ni_el_nombre_de_la_dieta()
    {
        var opciones = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        foreach (var proveedor in new IProveedorDeContexto[] { Menu(), Dieta_() })
        {
            var json = JsonSerializer.Serialize((await proveedor.ConstruirAsync(Caso(), CancellationToken.None))!.Bloque, opciones);

            Assert.DoesNotMatch(UnGuid(), json);
            Assert.DoesNotContain("Juan", json);
            Assert.DoesNotContain("Pérez", json);
            Assert.DoesNotContain(Dieta, json);
            Assert.DoesNotContain(EdadDelPaciente.ToString(CultureInfo.InvariantCulture), json);
            Assert.DoesNotContain("años", json);
            Assert.DoesNotContain("sala", json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Cada_numero_del_resumen_esta_en_las_cifras()
    {
        foreach (var proveedor in new IProveedorDeContexto[] { Menu(), Dieta_() })
        {
            var bloque = (await proveedor.ConstruirAsync(Caso(), CancellationToken.None))!.Bloque!;
            var numeros = UnNumero().Matches(bloque.Resumen)
                .Select(m => double.Parse(m.Value.Replace(',', '.'), CultureInfo.InvariantCulture))
                .ToList();

            Assert.NotEmpty(numeros);
            Assert.All(numeros, n => Assert.Contains(n, bloque.Cifras.Values));
        }
    }

    [Fact]
    public async Task Sin_valoracion_en_el_caso_o_inexistente_ninguno_devuelve_bloque()
    {
        var sinValoracion = new ContextoDeCaso([Paciente()], Hoy);
        var inexistente = new ContextoDeCaso([Paciente()], Hoy, valoracionId: Guid.NewGuid());

        foreach (var proveedor in new IProveedorDeContexto[] { Menu(), Dieta_() })
        {
            Assert.Null(await proveedor.ConstruirAsync(sinValoracion, CancellationToken.None));
            Assert.Null(await proveedor.ConstruirAsync(inexistente, CancellationToken.None));
        }
    }

    [Fact]
    public void AddIA_registra_los_dos_proveedores()
    {
        var servicios = new ServiceCollection();
        servicios.AddIA();

        var tipos = servicios.Where(s => s.ServiceType == typeof(IProveedorDeContexto)).Select(s => s.ImplementationType).ToList();

        Assert.Contains(typeof(ProveedorDeMenu), tipos);
        Assert.Contains(typeof(ProveedorDeDieta), tipos);
    }

    // ---- ayudas ----

    private ProveedorDeMenu Menu() => new(_valoraciones, _banco.MenusRepo, _catalogo.ItemsRepo, _nomencladores.GruposRepo);

    private ProveedorDeDieta Dieta_() => new(
        _valoraciones,
        _banco.MenusRepo,
        _banco.DietasRepo,
        _catalogo.ItemsRepo,
        _nomencladores.GruposRepo,
        _nomencladores.RestriccionesRepo,
        _conteo,
        Options.Create(new IAOptions { KMinimo = 5 }));

    private ProveedorDeValoracion Valoracion() => new(
        _valoraciones, _banco.MenusRepo, _banco.DietasRepo, _conteo, Options.Create(new IAOptions { KMinimo = 5 }));

    private Guid Grupo(Guid id, string nombre)
    {
        _nomencladores.Grupos.Add(new GrupoNutricional(id, nombre));
        return id;
    }

    private ValoracionNutricional Valorar(Menu menu)
    {
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), menu.Id, _pacienteId, Guid.NewGuid(), ResultadoNutricional.Buena.Id, Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        _valoraciones.Valoraciones.Add(valoracion);
        return valoracion;
    }

    private PacienteSnapshot Paciente(EstadoConsentimientoIA consentimiento = EstadoConsentimientoIA.NoRegistrado) => new()
    {
        Id = _pacienteId,
        Nombre = NombreDelPaciente,
        Edad = EdadDelPaciente,
        SalaId = _salaId,
        ConsentimientoIA = consentimiento,
        Dietas = new Dictionary<string, string> { [Dieta] = "terapeutica" },
    };

    private ContextoDeCaso Caso(EstadoConsentimientoIA consentimiento = EstadoConsentimientoIA.NoRegistrado)
        => Caso(_valoracion, consentimiento);

    private ContextoDeCaso Caso(ValoracionNutricional valoracion, EstadoConsentimientoIA consentimiento = EstadoConsentimientoIA.NoRegistrado)
        => new([Paciente(consentimiento)], Hoy, valoracionId: valoracion.Id, pacienteId: _pacienteId);

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex UnGuid();

    [GeneratedRegex(@"(?<![\w-])-?\d+(?:,\d+)?")]
    private static partial Regex UnNumero();

    private void AssertInvarianteCifras(BloqueDeContexto bloque)
    {
        var numeros = UnNumero().Matches(bloque.Resumen)
            .Select(m => double.Parse(m.Value.Replace(',', '.'), CultureInfo.InvariantCulture))
            .ToList();

        Assert.NotEmpty(numeros);
        Assert.All(numeros, n => Assert.Contains(n, bloque.Cifras.Values));
    }

    private sealed class ConteoFalso : IConteoDePacientesPorDieta
    {
        public int Pacientes { get; set; }
        public List<(string Dieta, int Minima, int? Maxima)> Consultas { get; } = [];
        public Task<int> ContarAsync(string nombreDieta, int edadMinima, int? edadMaxima, CancellationToken ct)
        {
            Consultas.Add((nombreDieta, edadMinima, edadMaxima));
            return Task.FromResult(Pacientes);
        }
    }
}
