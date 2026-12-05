using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="CatalogoApi"/> contra un <see cref="HttpMessageHandler"/> falso (issue #65).</summary>
public sealed class CatalogoApiTests
{
    private static CatalogoApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ListarGruposAsync_pide_la_ruta_de_nomencladores_y_deserializa_la_lista()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, """[{"id":"$ID","nombre":"Cereales"}]""".Replace("$ID", id.ToString())));

        var grupos = await Crear(handler).ListarGruposAsync();

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal("/api/nomencladores/grupos-nutricionales", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal([new Nomenclador(id, "Cereales")], grupos);
    }

    [Fact]
    public async Task ListarTiposPreparacionAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear(handler).ListarTiposPreparacionAsync();

        Assert.Equal("/api/nomencladores/tipos-preparacion", handler.Recibida!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ListarNivelesCaloricosAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear(handler).ListarNivelesCaloricosAsync();

        Assert.Equal("/api/nomencladores/niveles-caloricos", handler.Recibida!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ListarRestriccionesAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear(handler).ListarRestriccionesAsync();

        Assert.Equal("/api/nomencladores/restricciones-alimentarias", handler.Recibida!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ListarProgramas_y_especialidades_piden_sus_rutas_de_nomencladores()
    {
        var rutas = new List<string>();
        var handler = new HandlerFalso(req =>
        {
            rutas.Add(req.RequestUri!.AbsolutePath);
            return Json(req, "[]");
        });
        var api = Crear(handler);

        await api.ListarProgramasAsync();
        await api.ListarEspecialidadesAsync();

        Assert.Equal(
            ["/api/nomencladores/programas-atencion", "/api/nomencladores/especialidades"],
            rutas);
    }

    [Fact]
    public async Task CrearNomencladorAsync_envia_post_a_la_ruta_del_tipo_elegido()
    {
        var creado = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{creado}}"}"""));

        var id = await Crear(handler).CrearNomencladorAsync(
            TipoDeNomenclador.ProgramasAtencion,
            new NomencladorFormulario { Nombre = "Atención primaria" });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/nomencladores/programas-atencion", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal(creado, id);
    }

    [Theory]
    [InlineData(TipoDeNomenclador.GruposNutricionales, "/api/nomencladores/grupos-nutricionales")]
    [InlineData(TipoDeNomenclador.RestriccionesAlimentarias, "/api/nomencladores/restricciones-alimentarias")]
    [InlineData(TipoDeNomenclador.Especialidades, "/api/nomencladores/especialidades")]
    public async Task CrearNomencladorAsync_resuelve_todas_las_rutas_administrables(
        TipoDeNomenclador tipo,
        string rutaEsperada)
    {
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{Guid.NewGuid()}}"}"""));

        await Crear(handler).CrearNomencladorAsync(tipo, new NomencladorFormulario { Nombre = "Nombre" });

        Assert.Equal(rutaEsperada, handler.Recibida!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task CrearNomencladorAsync_rechaza_un_tipo_no_administrable()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Crear(handler).CrearNomencladorAsync(
            (TipoDeNomenclador)999,
            new NomencladorFormulario { Nombre = "Nombre" }));
    }

    [Fact]
    public async Task EliminarNomencladorAsync_envia_delete_a_la_ruta_del_elemento()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).EliminarNomencladorAsync(TipoDeNomenclador.Especialidades, id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/nomencladores/especialidades/{id}", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ListarDietasAsync_arma_la_ruta_paginada_con_el_programa()
    {
        var programa = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":2,"size":5}"""));

        await Crear(handler).ListarDietasAsync(programa, 2, 5);

        var query = handler.Recibida!.RequestUri!.Query;
        Assert.Equal("/api/dietas", handler.Recibida.RequestUri.AbsolutePath);
        Assert.Contains($"programa={programa}", query);
        Assert.Contains("page=2", query);
        Assert.Contains("size=5", query);
    }

    [Fact]
    public async Task ListarDietasAsync_no_incluye_programa_si_no_se_filtra()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":1,"size":10}"""));

        await Crear(handler).ListarDietasAsync(null, 1, 10);

        Assert.DoesNotContain("programa=", handler.Recibida!.RequestUri!.Query);
    }

    [Fact]
    public async Task ObtenerDietaAsync_pide_la_ruta_y_deserializa_las_relaciones()
    {
        var dietaId = Guid.NewGuid();
        var grupoId = Guid.NewGuid();
        var restriccionId = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"id":"{{dietaId}}","nombre":"Basal","programaAtencionId":"{{Guid.Empty}}","grupos":[{"grupoNutricionalId":"{{grupoId}}","tipo":1}],"restricciones":["{{restriccionId}}"]}"""));

        var dieta = await Crear(handler).ObtenerDietaAsync(dietaId);

        Assert.Equal($"/api/dietas/{dietaId}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal("Basal", dieta.Nombre);
        Assert.Equal(new GrupoCubierto(grupoId, TipoCobertura.Restringido), Assert.Single(dieta.Grupos));
        Assert.Equal([restriccionId], dieta.Restricciones);
    }

    [Fact]
    public async Task ObtenerDisponibilidadCaloricaAsync_pide_la_ruta_de_la_dieta_y_deserializa_los_niveles_en_su_orden()
    {
        var dietaId = Guid.NewGuid();
        var bajo = Guid.NewGuid();
        var alto = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"dietaId":"{{dietaId}}","porNivel":[{"nivelCaloricoId":"{{bajo}}","nivelCaloricoNombre":"Bajo","itemsDelBanco":12,"itemsEnMenusFinales":3},{"nivelCaloricoId":"{{alto}}","nivelCaloricoNombre":"Alto","itemsDelBanco":5,"itemsEnMenusFinales":0}]}"""));

        var disponibilidad = await Crear(handler).ObtenerDisponibilidadCaloricaAsync(dietaId);

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}/disponibilidad-calorica", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal(dietaId, disponibilidad.DietaId);
        Assert.Equal(
            [new DisponibilidadPorNivel(bajo, "Bajo", 12, 3), new DisponibilidadPorNivel(alto, "Alto", 5, 0)],
            disponibilidad.PorNivel);
    }

    [Fact]
    public async Task ObtenerDisponibilidadCaloricaAsync_de_una_dieta_que_no_existe_lanza_el_404_con_su_mensaje()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("""{"detail":"La dieta no existe."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerDisponibilidadCaloricaAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        Assert.Equal("La dieta no existe.", error.Message);
    }

    [Fact]
    public async Task AgregarGrupoDietaAsync_envia_el_tipo_de_cobertura_a_la_ruta_de_la_dieta()
    {
        var dietaId = Guid.NewGuid();
        var grupoId = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).AgregarGrupoDietaAsync(dietaId, new GrupoCubiertoFormulario
        {
            GrupoNutricionalId = grupoId,
            Tipo = TipoCobertura.Restringido,
        });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}/grupos", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Contains(grupoId.ToString(), cuerpo);
        Assert.Contains("1", cuerpo);
    }

    [Fact]
    public async Task CrearDietaAsync_envia_nombre_programa_grupos_y_restricciones_y_devuelve_el_id()
    {
        var creada = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        var restriccion = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{creada}}"}""");
        });

        var id = await Crear(handler).CrearDietaAsync(new DietaFormulario
        {
            Nombre = "Dieta renal",
            ProgramaAtencionId = programa,
            Grupos = [new() { GrupoNutricionalId = grupo, Tipo = TipoCobertura.Requerido }],
            Restricciones = [restriccion],
        });

        Assert.Equal(creada, id);
        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/dietas", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("Dieta renal", json.RootElement.GetProperty("nombre").GetString());
        Assert.Equal(programa, json.RootElement.GetProperty("programaAtencionId").GetGuid());
        var grupos = json.RootElement.GetProperty("grupos");
        Assert.Equal(grupo, grupos[0].GetProperty("grupoNutricionalId").GetGuid());
        Assert.Equal((int)TipoCobertura.Requerido, grupos[0].GetProperty("tipo").GetInt32());
        Assert.Equal(restriccion, json.RootElement.GetProperty("restricciones")[0].GetGuid());
    }

    [Fact]
    public async Task ActualizarDietaAsync_envia_put_con_el_nombre_y_el_programa()
    {
        var dietaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).ActualizarDietaAsync(dietaId, new DatosDeDietaFormulario { Nombre = "Dieta blanda", ProgramaAtencionId = programa });

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("Dieta blanda", json.RootElement.GetProperty("nombre").GetString());
        Assert.Equal(programa, json.RootElement.GetProperty("programaAtencionId").GetGuid());
    }

    [Fact]
    public async Task EliminarDietaAsync_envia_delete_a_la_ruta_de_la_dieta()
    {
        var dietaId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).EliminarDietaAsync(dietaId);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ObtenerRestriccionAsync_trae_la_restriccion_con_sus_grupos_excluidos()
    {
        var id = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"id":"{{id}}","nombre":"Sin gluten","gruposExcluidos":[{"id":"{{grupo}}","nombre":"Cereales"}]}"""));

        var restriccion = await Crear(handler).ObtenerRestriccionAsync(id);

        Assert.Equal($"/api/nomencladores/restricciones-alimentarias/{id}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal("Sin gluten", restriccion.Nombre);
        Assert.Equal([new Nomenclador(grupo, "Cereales")], restriccion.GruposExcluidos);
    }

    [Fact]
    public async Task ExcluirGrupoAsync_envia_el_grupo_a_la_restriccion()
    {
        var restriccion = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).ExcluirGrupoAsync(restriccion, grupo);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/nomencladores/restricciones-alimentarias/{restriccion}/grupos-excluidos", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(grupo, json.RootElement.GetProperty("grupoNutricionalId").GetGuid());
    }

    [Fact]
    public async Task QuitarExclusionAsync_envia_delete_con_el_grupo_en_la_ruta()
    {
        var restriccion = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).QuitarExclusionAsync(restriccion, grupo);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal(
            $"/api/nomencladores/restricciones-alimentarias/{restriccion}/grupos-excluidos/{grupo}",
            handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task AgregarRestriccionDietaAsync_envia_post_a_la_ruta_de_la_dieta()
    {
        var dietaId = Guid.NewGuid();
        var restriccionId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).AgregarRestriccionDietaAsync(dietaId, restriccionId);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}/restricciones", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Quitar_relaciones_de_dieta_envia_delete_a_las_rutas_correctas()
    {
        var rutas = new List<string>();
        var handler = new HandlerFalso(req =>
        {
            rutas.Add(req.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var dietaId = Guid.NewGuid();
        var grupoId = Guid.NewGuid();
        var restriccionId = Guid.NewGuid();
        var api = Crear(handler);

        await api.QuitarGrupoDietaAsync(dietaId, grupoId);
        await api.QuitarRestriccionDietaAsync(dietaId, restriccionId);

        Assert.Equal(
            [$"/api/dietas/{dietaId}/grupos/{grupoId}", $"/api/dietas/{dietaId}/restricciones/{restriccionId}"],
            rutas);
    }

    [Fact]
    public async Task ListarAlimentosAsync_arma_la_ruta_paginada_con_los_filtros_presentes()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":2,"size":5}"""));
        var grupo = Guid.NewGuid();
        var nivel = Guid.NewGuid();

        await Crear(handler).ListarAlimentosAsync(grupo, null, nivel, 2, 5);

        var query = handler.Recibida!.RequestUri!.Query;
        Assert.Contains("page=2", query);
        Assert.Contains("size=5", query);
        Assert.Contains($"grupo={grupo}", query);
        Assert.Contains($"nivel={nivel}", query);
        Assert.DoesNotContain("tipo=", query);
    }

    [Fact]
    public async Task ListarTodosLosAlimentosAsync_junta_todas_las_paginas()
    {
        var idsPagina1 = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList();
        var idsPagina2 = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList();
        var peticiones = 0;
        var handler = new HandlerFalso(req =>
        {
            peticiones++;
            var esPrimera = req.RequestUri!.Query.Contains("page=1");
            var data = string.Join(',', (esPrimera ? idsPagina1 : idsPagina2).Select(AlimentoJson));
            return Json(req, $$"""{"data":[{{data}}],"total":110,"page":{{(esPrimera ? 1 : 2)}},"size":100}""");
        });

        var alimentos = await Crear(handler).ListarTodosLosAlimentosAsync();

        Assert.Equal(2, peticiones);
        Assert.Equal(110, alimentos.Count);
        Assert.Equal(idsPagina1.Concat(idsPagina2), alimentos.Select(a => a.Id));
    }

    [Fact]
    public async Task ListarTodasLasDietasAsync_junta_todas_las_paginas()
    {
        var idsPagina1 = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList();
        var idsPagina2 = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList();
        var peticiones = 0;
        var handler = new HandlerFalso(req =>
        {
            peticiones++;
            var esPrimera = req.RequestUri!.Query.Contains("page=1");
            var data = string.Join(',', (esPrimera ? idsPagina1 : idsPagina2).Select(DietaJson));
            return Json(req, $$"""{"data":[{{data}}],"total":110,"page":{{(esPrimera ? 1 : 2)}},"size":100}""");
        });

        var dietas = await Crear(handler).ListarTodasLasDietasAsync();

        Assert.Equal(2, peticiones);
        Assert.Equal(idsPagina1.Concat(idsPagina2), dietas.Select(d => d.Id));
    }

    private static string AlimentoJson(Guid id)
        => $$"""{"id":"{{id}}","nombre":"Avena","grupoNutricionalId":"{{Guid.Empty}}","tipoPreparacionId":"{{Guid.Empty}}","nivelCaloricoId":"{{Guid.Empty}}","nutricionistaId":"{{Guid.Empty}}"}""";

    private static string DietaJson(Guid id)
        => $$"""{"id":"{{id}}","nombre":"Dieta basal","programaAtencionId":"{{Guid.Empty}}","cantidadDeGrupos":0,"cantidadDeRestricciones":0}""";

    [Fact]
    public async Task CrearAlimentoAsync_envia_post_con_el_formulario_y_devuelve_el_id()
    {
        var creado = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{creado}}"}"""));
        var formulario = new ClasificacionFormulario { Nombre = "Avena", GrupoNutricionalId = Guid.NewGuid() };

        var id = await Crear(handler).CrearAlimentoAsync(formulario);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/alimentos", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal(creado, id);
    }

    [Fact]
    public async Task ActualizarAlimentoAsync_envia_put_solo_con_la_clasificacion()
    {
        var id = Guid.NewGuid();
        HttpRequestMessage? recibida = null;
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            recibida = req;
            cuerpo = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).ActualizarAlimentoAsync(id, new ClasificacionFormulario { Nombre = "Avena" });

        Assert.Equal(HttpMethod.Put, recibida!.Method);
        Assert.Equal($"/api/alimentos/{id}", recibida.RequestUri!.AbsolutePath);
        Assert.DoesNotContain("nombre", cuerpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EliminarAlimentoAsync_envia_delete_sin_cuerpo()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).EliminarAlimentoAsync(id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Null(handler.Recibida.Content);
    }

    [Fact]
    public async Task CrearPlatoAsync_envia_la_clasificacion_y_los_ingredientes()
    {
        var creado = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{creado}}"}""");
        });
        var ingredientes = new List<IngredienteFormulario> { new() { AlimentoId = Guid.NewGuid(), Cantidad = 2m } };

        var id = await Crear(handler).CrearPlatoAsync(new ClasificacionFormulario { Nombre = "Avena con leche" }, ingredientes);

        Assert.Equal(creado, id);
        Assert.Contains("ingredientes", cuerpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ListarPlatosAsync_arma_la_ruta_paginada_con_el_filtro_de_tipo()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":1,"size":10}"""));
        var tipo = Guid.NewGuid();

        await Crear(handler).ListarPlatosAsync(null, tipo, null, 1, 10);

        var query = handler.Recibida!.RequestUri!.Query;
        Assert.Contains($"tipo={tipo}", query);
        Assert.DoesNotContain("grupo=", query);
        Assert.DoesNotContain("nivel=", query);
    }

    [Fact]
    public async Task ObtenerPlatoAsync_pide_la_ruta_del_plato()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{id}}","nombre":"Avena con leche","grupoNutricionalId":"{{Guid.Empty}}","tipoPreparacionId":"{{Guid.Empty}}","nivelCaloricoId":"{{Guid.Empty}}","nutricionistaId":"{{Guid.Empty}}","ingredientes":[]}"""));

        var plato = await Crear(handler).ObtenerPlatoAsync(id);

        Assert.Equal($"/api/platos/{id}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(id, plato.Id);
    }

    [Fact]
    public async Task ActualizarPlatoAsync_envia_put_solo_con_la_clasificacion()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).ActualizarPlatoAsync(id, new ClasificacionFormulario { Nombre = "Avena con leche" });

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task EliminarPlatoAsync_envia_delete_sin_cuerpo()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).EliminarPlatoAsync(id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Null(handler.Recibida.Content);
    }

    [Fact]
    public async Task AgregarIngredienteAsync_envia_post_a_la_ruta_del_plato()
    {
        var platoId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).AgregarIngredienteAsync(platoId, new IngredienteFormulario { AlimentoId = Guid.NewGuid(), Cantidad = 1m });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{platoId}/ingredientes", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task QuitarIngredienteAsync_envia_delete_a_la_ruta_del_alimento()
    {
        var platoId = Guid.NewGuid();
        var alimentoId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).QuitarIngredienteAsync(platoId, alimentoId);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{platoId}/ingredientes/{alimentoId}", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task LanzarSiErrorAsync_usa_el_detail_de_ProblemDetails_cuando_lo_hay()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"detail":"El alimento está en uso."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
        Assert.Equal("El alimento está en uso.", error.Message);
    }

    [Fact]
    public async Task LanzarSiErrorAsync_usa_un_mensaje_generico_si_el_cuerpo_no_es_ProblemDetails()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html>falla</html>", Encoding.UTF8, "text/html")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
        Assert.Equal("La API respondió 500.", error.Message);
    }

    [Fact]
    public async Task LanzarSiErrorAsync_usa_un_mensaje_generico_si_no_hay_cuerpo()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API respondió 404.", error.Message);
    }

    [Fact]
    public async Task ObtenerAsync_lanza_si_la_respuesta_exitosa_viene_vacia()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null", Encoding.UTF8, "application/json") });

        await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerAlimentoAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task EnviarAsync_lanza_si_la_respuesta_exitosa_viene_vacia()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        });

        await Assert.ThrowsAsync<ApiException>(() => Crear(handler).CrearAlimentoAsync(new ClasificacionFormulario()));
    }

    [Fact]
    public async Task LanzarSiErrorAsync_conserva_el_mensaje_generico_si_detail_esta_vacio()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"detail":" "}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API respondió 400.", error.Message);
    }

    [Fact]
    public async Task LanzarSiErrorAsync_conserva_el_mensaje_generico_si_no_hay_detail()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API respondió 400.", error.Message);
    }

    [Fact]
    public async Task ObtenerFichaAlimentoAsync_pide_la_ruta_del_alimento_y_devuelve_null_en_404()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var ficha = await Crear(handler).ObtenerFichaAlimentoAsync(id);

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal($"/api/alimentos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Null(ficha);
    }

    [Fact]
    public async Task ObtenerFichaAlimentoAsync_deserializa_la_ficha_del_alimento()
    {
        var id = Guid.NewGuid();
        var alimentoId = Guid.NewGuid();
        var json = """
            {
                "itemId": "{{ID}}",
                "porcionReferencia": {"cantidad": 100, "unidad": "g"},
                "macronutrientes": {"energia": 200, "proteinas": 10},
                "micronutrientes": {"hierro": 2},
                "alergenos": ["gluten"],
                "modoPreparacion": {"horno": 180},
                "ingredientes": [{"alimentoId": "{{IID}}", "nombre": "Avena", "aporte": {"carbohidratos": 50}}],
                "actualizadoEn": "2026-01-01T00:00:00Z"
            }
            """.Replace("{{ID}}", alimentoId.ToString()).Replace("{{IID}}", Guid.NewGuid().ToString());
        var handler = new HandlerFalso(req => Json(req, json));

        var ficha = await Crear(handler).ObtenerFichaAlimentoAsync(id);

        Assert.Equal($"/api/alimentos/{id}/ficha", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.NotNull(ficha);
        Assert.Equal(alimentoId, ficha!.ItemId);
        Assert.Equal(100, ficha.PorcionReferencia!.Cantidad);
        Assert.Equal("g", ficha.PorcionReferencia.Unidad);
        Assert.Equal(200, ficha.Macronutrientes!["energia"]!.GetValue<double>());
        Assert.Equal("gluten", Assert.Single(ficha.Alergenos));
        Assert.Equal(180, ficha.ModoPreparacion!["horno"]!.GetValue<double>());
        Assert.Single(ficha.Ingredientes);
    }

    [Fact]
    public async Task ObtenerFichaPlatoAsync_pide_la_ruta_del_plato_y_devuelve_null_en_404()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var ficha = await Crear(handler).ObtenerFichaPlatoAsync(id);

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Null(ficha);
    }

    [Fact]
    public async Task ObtenerFichaPlatoAsync_deserializa_la_ficha_del_plato()
    {
        var id = Guid.NewGuid();
        var platoId = Guid.NewGuid();
        var json = """
            {
                "itemId": "{{ID}}",
                "porcionReferencia": {"cantidad": 350, "unidad": "ración"},
                "macronutrientes": {"energia": 450},
                "micronutrientes": {},
                "alergenos": null,
                "modoPreparacion": {"pasos": "cocinar"},
                "ingredientes": null,
                "actualizadoEn": "2026-01-01T00:00:00Z"
            }
            """.Replace("{{ID}}", platoId.ToString());
        var handler = new HandlerFalso(req => Json(req, json));

        var ficha = await Crear(handler).ObtenerFichaPlatoAsync(id);

        Assert.Equal($"/api/platos/{id}/ficha", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.NotNull(ficha);
        Assert.Equal(platoId, ficha!.ItemId);
        Assert.Equal(350, ficha.PorcionReferencia!.Cantidad);
        Assert.Null(ficha.Alergenos);
        Assert.Null(ficha.Ingredientes);
        Assert.Empty(ficha.Micronutrientes);
    }

    [Fact]
    public async Task ObtenerFichaAlimentoAsync_propaga_errores_que_no_son_404()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("""{"detail":"Error interno."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
        Assert.Equal("Error interno.", error.Message);
    }

    [Fact]
    public async Task ObtenerFichaPlatoAsync_propaga_errores_que_no_son_404()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"MongoDB no responde."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaPlatoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("MongoDB no responde.", error.Message);
    }

    [Fact]
    public async Task GuardarFichaAlimentoAsync_envia_put_con_cuerpo_camelCase_y_devuelve_la_ficha_guardada()
    {
        var id = Guid.NewGuid();
        var guardadaId = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"itemId":"{{guardadaId}}","porcionReferencia":{"cantidad":100,"unidad":"g"},"macronutrientes":{"energia":200},"micronutrientes":{},"alergenos":["gluten"],"modoPreparacion":{"horno":180},"ingredientes":null}""");
        });

        var ficha = new FichaNutricional(
            id,
            new PorcionReferencia(100, "g"),
            new JsonObject { ["energia"] = 200 },
            new JsonObject(),
            ["gluten"],
            new JsonObject { ["horno"] = 180 },
            null);

        var resultado = await Crear(handler).GuardarFichaAlimentoAsync(id, ficha);

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/alimentos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.NotNull(cuerpo);
        Assert.Contains("porcionReferencia", cuerpo);
        Assert.Contains("macronutrientes", cuerpo);
        Assert.Contains("micronutrientes", cuerpo);
        Assert.Contains("alergenos", cuerpo);
        Assert.Contains("modoPreparacion", cuerpo);
        Assert.NotNull(resultado);
        Assert.Equal(guardadaId, resultado.ItemId);
    }

    [Fact]
    public async Task GuardarFichaPlatoAsync_envia_put_con_cuerpo_camelCase_y_devuelve_la_ficha_guardada()
    {
        var id = Guid.NewGuid();
        var ingredienteId = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            var json = """
                {
                    "itemId": "{{ID}}",
                    "porcionReferencia": {"cantidad": 100, "unidad": "g"},
                    "macronutrientes": {"energia": 200},
                    "micronutrientes": {},
                    "alergenos": ["gluten"],
                    "modoPreparacion": {"horno": 180},
                    "ingredientes": [{"alimentoId": "{{IID}}", "aporte": {"carbohidratos": 50}}]
                }
                """.Replace("{{ID}}", id.ToString()).Replace("{{IID}}", ingredienteId.ToString());
            return Json(req, json);
        });

        var ficha = new FichaNutricional(
            id,
            new PorcionReferencia(100, "g"),
            new JsonObject { ["energia"] = 200 },
            new JsonObject(),
            ["gluten"],
            new JsonObject { ["horno"] = 180 },
            [new IngredienteDeFicha(ingredienteId, "Avena", new JsonObject { ["carbohidratos"] = 50 })]);

        var resultado = await Crear(handler).GuardarFichaPlatoAsync(id, ficha);

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.NotNull(cuerpo);
        Assert.Contains("ingredientes", cuerpo);
        Assert.Contains(ingredienteId.ToString(), cuerpo);
        Assert.NotNull(resultado);
        Assert.Single(resultado.Ingredientes);
    }

    [Fact]
    public async Task GuardarFichaAlimentoAsync_envia_ingredientes_nulos_cuando_la_ficha_no_los_tiene()
    {
        var id = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, """{"itemId":"00000000-0000-0000-0000-000000000000"}""");
        });

        var ficha = new FichaNutricional(
            id, null, null, null, null, null, null);

        await Crear(handler).GuardarFichaAlimentoAsync(id, ficha);

        Assert.NotNull(cuerpo);
        // Ingredientes nulo se envía como null, no se omite.
        Assert.Contains("\"ingredientes\":null", cuerpo);
    }

    [Fact]
    public async Task GuardarFichaAsync_devuelve_422_con_errores_por_campo()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new StringContent("""{"detail":"Ficha inválida.","errores":{"macronutrientes":["La energía es obligatoria."]}}""", Encoding.UTF8, "application/problem+json")
        });

        var ficha = new FichaNutricional(id, null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaAlimentoAsync(id, ficha));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, error.StatusCode);
        Assert.Equal("Ficha inválida.", error.Message);
        Assert.Contains("macronutrientes", error.Errores.Keys);
        Assert.Contains("La energía es obligatoria.", error.Errores["macronutrientes"]);
    }

    [Fact]
    public async Task GuardarFichaPlatoAsync_propaga_503_mongo_no_configurado()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var ficha = new FichaNutricional(id, null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaPlatoAsync(id, ficha));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }

    [Fact]
    public async Task ObtenerFichaAlimentoAsync_propaga_503_mongo_no_configurado()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }

    [Fact]
    public async Task ObtenerFichaPlatoAsync_propaga_503_mongo_no_configurado()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaPlatoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }

    [Fact]
    public async Task GuardarFichaAlimentoAsync_propaga_503_mongo_no_configurado()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var ficha = new FichaNutricional(id, null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaAlimentoAsync(id, ficha));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }

    private static HttpResponseMessage Json(HttpRequestMessage _, string json)
        => new(HttpStatusCode.OK) { Content = JsonContent.Create(JsonDocument.Parse(json).RootElement) };

    private sealed class HandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? Recibida { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Recibida = request;
            return Task.FromResult(responder(request));
        }
    }

    [Fact]
    public async Task ObtenerFichaAlimentoAsync_con_respuesta_vacia_lanza_ApiException()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null", Encoding.UTF8, "application/json") });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API devolvió una respuesta vacía.", error.Message);
    }

    [Fact]
    public async Task GuardarFichaAlimentoAsync_con_respuesta_vacia_lanza_ApiException()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null", Encoding.UTF8, "application/json") });
        var ficha = new FichaNutricional(Guid.NewGuid(), null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaAlimentoAsync(ficha.ItemId, ficha));

        Assert.Equal("La API devolvió una respuesta vacía.", error.Message);
    }
}
