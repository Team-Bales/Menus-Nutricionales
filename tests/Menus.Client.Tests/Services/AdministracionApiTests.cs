using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Administracion;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas del contrato HTTP de <see cref="AdministracionApi"/> (issue #76).</summary>
public sealed class AdministracionApiTests
{
    private static AdministracionApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task RetirarRolJefeAsync_envia_DELETE_a_la_ruta_del_nutricionista()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).RetirarRolJefeAsync(id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/nutricionistas/{id}/rol-jefe", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ListarNutricionistasAsync_usa_la_ruta_paginada_y_el_filtro_de_especialidad()
    {
        var especialidad = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":2,"size":5}"""));

        await Crear(handler).ListarNutricionistasAsync(especialidad, 2, 5);

        Assert.Equal("/api/nutricionistas", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Contains($"especialidadId={especialidad}", handler.Recibida.RequestUri.Query);
        Assert.Contains("page=2", handler.Recibida.RequestUri.Query);
        Assert.Contains("size=5", handler.Recibida.RequestUri.Query);
    }

    [Fact]
    public async Task ListarNutricionistasAsync_omite_el_filtro_cuando_no_se_indica_especialidad()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":1,"size":10}"""));

        await Crear(handler).ListarNutricionistasAsync(null, 1, 10);

        Assert.DoesNotContain("especialidadId=", handler.Recibida!.RequestUri!.Query);
    }

    [Fact]
    public async Task ObtenerNutricionistaAsync_deserializa_sus_dietas_autorizadas()
    {
        var nutricionista = Guid.NewGuid();
        var dieta = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{nutricionista}}","nombre":"Ana","especialidadId":"{{Guid.Empty}}","esJefe":false,"dietasAutorizadas":[{"dietaId":"{{dieta}}"}]}"""));

        var detalle = await Crear(handler).ObtenerNutricionistaAsync(nutricionista);

        Assert.Equal($"/api/nutricionistas/{nutricionista}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(dieta, Assert.Single(detalle.DietasAutorizadas).DietaId);
    }

    [Fact]
    public async Task ListarPacientesAsync_usa_la_ruta_paginada_con_los_filtros_de_sala_y_dieta()
    {
        var sala = Guid.NewGuid();
        var dieta = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":1,"size":10}"""));

        await Crear(handler).ListarPacientesAsync(sala, dieta, 1, 10);

        Assert.Equal("/api/pacientes", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Contains($"sala={sala}", handler.Recibida.RequestUri.Query);
        Assert.Contains($"dieta={dieta}", handler.Recibida.RequestUri.Query);
        Assert.Contains("page=1", handler.Recibida.RequestUri.Query);
        Assert.Contains("size=10", handler.Recibida.RequestUri.Query);
    }

    [Fact]
    public async Task ListarPacientesAsync_omite_los_filtros_que_no_se_indican()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":1,"size":10}"""));

        await Crear(handler).ListarPacientesAsync(null, null, 1, 10);

        Assert.DoesNotContain("sala=", handler.Recibida!.RequestUri!.Query);
        Assert.DoesNotContain("dieta=", handler.Recibida.RequestUri.Query);
    }

    [Fact]
    public async Task ObtenerPacienteAsync_deserializa_la_sala_y_las_dietas_inscritas()
    {
        var paciente = Guid.NewGuid();
        var sala = Guid.NewGuid();
        var dieta = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{paciente}}","nombre":"Luis","edad":45,"sala":{"id":"{{sala}}","nombre":"Sala 101"},"dietas":[{"id":"{{dieta}}","nombre":"Dieta basal"}]}"""));

        var detalle = await Crear(handler).ObtenerPacienteAsync(paciente);

        Assert.Equal($"/api/pacientes/{paciente}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(new SalaDelPaciente(sala, "Sala 101"), detalle.Sala);
        Assert.Equal(new DietaInscrita(dieta, "Dieta basal"), Assert.Single(detalle.Dietas));
    }

    [Fact]
    public async Task Inscribir_y_desinscribir_envian_las_rutas_y_el_cuerpo()
    {
        var solicitudes = new List<HttpRequestMessage>();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            solicitudes.Add(req);
            if (req.Method == HttpMethod.Post)
            {
                cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            }

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var paciente = Guid.NewGuid();
        var dieta = Guid.NewGuid();
        var api = Crear(handler);

        await api.InscribirPacienteEnDietaAsync(paciente, dieta);
        await api.DesinscribirPacienteDeDietaAsync(paciente, dieta);

        Assert.Equal(HttpMethod.Post, solicitudes[0].Method);
        Assert.Equal($"/api/pacientes/{paciente}/dietas", solicitudes[0].RequestUri!.AbsolutePath);
        Assert.Contains(dieta.ToString(), cuerpo);
        Assert.Equal(HttpMethod.Delete, solicitudes[1].Method);
        Assert.Equal($"/api/pacientes/{paciente}/dietas/{dieta}", solicitudes[1].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Registrar_y_revocar_el_consentimiento_para_la_ia_envian_las_rutas()
    {
        var rutas = new List<(HttpMethod Metodo, string Ruta)>();
        var handler = new HandlerFalso(req =>
        {
            rutas.Add((req.Method, req.RequestUri!.AbsolutePath));
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var paciente = Guid.NewGuid();
        var api = Crear(handler);

        await api.RegistrarConsentimientoIAAsync(paciente);
        await api.RevocarConsentimientoIAAsync(paciente);

        Assert.Equal(
            [
                (HttpMethod.Post, $"/api/pacientes/{paciente}/consentimiento-ia"),
                (HttpMethod.Delete, $"/api/pacientes/{paciente}/consentimiento-ia"),
            ],
            rutas);
    }

    [Fact]
    public async Task ObtenerPacienteAsync_deserializa_el_consentimiento_para_la_ia()
    {
        var paciente = Guid.NewGuid();
        var sala = Guid.NewGuid();
        var usuario = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""
            {"id":"{{paciente}}","nombre":"Luis","edad":45,
             "sala":{"id":"{{sala}}","nombre":"Sala 101"},"dietas":[],
             "consentimientoIA":{"otorgado":true,"fecha":"2026-03-04T05:06:07Z","registradoPorUsuarioId":"{{usuario}}","registradoPorEmail":"nutri@centro.test"} }
            """));

        var detalle = await Crear(handler).ObtenerPacienteAsync(paciente);

        Assert.NotNull(detalle.ConsentimientoIA);
        Assert.True(detalle.ConsentimientoIA.Otorgado);
        Assert.Equal(usuario, detalle.ConsentimientoIA.RegistradoPorUsuarioId);
        Assert.Equal("nutri@centro.test", detalle.ConsentimientoIA.RegistradoPorEmail);
        Assert.NotNull(detalle.ConsentimientoIA.Fecha);
    }

    [Fact]
    public async Task Operaciones_de_autorizacion_y_jefatura_envian_las_rutas_correctas()
    {
        var rutas = new List<(HttpMethod Metodo, string Ruta)>();
        var handler = new HandlerFalso(req =>
        {
            rutas.Add((req.Method, req.RequestUri!.AbsolutePath));
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var nutricionista = Guid.NewGuid();
        var dieta = Guid.NewGuid();
        var api = Crear(handler);

        await api.AutorizarDietaAsync(nutricionista, dieta);
        await api.RevocarDietaAsync(nutricionista, dieta);
        await api.AsignarRolJefeAsync(nutricionista);

        Assert.Equal(
            [
                (HttpMethod.Post, $"/api/nutricionistas/{nutricionista}/dietas"),
                (HttpMethod.Delete, $"/api/nutricionistas/{nutricionista}/dietas/{dieta}"),
                (HttpMethod.Post, $"/api/nutricionistas/{nutricionista}/rol-jefe"),
            ],
            rutas);
    }

    [Fact]
    public async Task Salas_usan_las_rutas_y_cuerpos_correctos()
    {
        var solicitudes = new List<HttpRequestMessage>();
        var sala = Guid.NewGuid();
        var handler = new HandlerFalso(req =>
        {
            solicitudes.Add(req);
            return req.Method == HttpMethod.Post ? Json(req, $$"""{"id":"{{sala}}"}""") : new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var api = Crear(handler);

        await api.CrearSalaAsync(new SalaFormulario { Nombre = "Sala 101" });
        await api.ActualizarSalaAsync(sala, new SalaFormulario { Nombre = "Sala A" });
        await api.EliminarSalaAsync(sala);

        Assert.Equal(HttpMethod.Post, solicitudes[0].Method);
        Assert.Equal("/api/salas", solicitudes[0].RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Put, solicitudes[1].Method);
        Assert.Equal($"/api/salas/{sala}", solicitudes[1].RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Delete, solicitudes[2].Method);
        Assert.Equal($"/api/salas/{sala}", solicitudes[2].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Actualizar_nutricionista_y_paciente_envian_put_con_sus_datos()
    {
        var cuerpos = new List<string>();
        var solicitudes = new List<HttpRequestMessage>();
        var handler = new HandlerFalso(req =>
        {
            solicitudes.Add(req);
            cuerpos.Add(req.Content!.ReadAsStringAsync().Result);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var nutricionista = Guid.NewGuid();
        var paciente = Guid.NewGuid();
        var especialidad = Guid.NewGuid();
        var sala = Guid.NewGuid();
        var api = Crear(handler);

        await api.ActualizarNutricionistaAsync(nutricionista, new NutricionistaEdicionFormulario
        {
            Nombre = "Ana Pérez",
            EspecialidadId = especialidad,
        });
        await api.ActualizarPacienteAsync(paciente, new PacienteEdicionFormulario
        {
            Nombre = "Luis García",
            Edad = 70,
            SalaId = sala,
        });

        Assert.Equal(HttpMethod.Put, solicitudes[0].Method);
        Assert.Equal($"/api/nutricionistas/{nutricionista}", solicitudes[0].RequestUri!.AbsolutePath);
        using var nutricionistaJson = JsonDocument.Parse(cuerpos[0]);
        Assert.Equal("Ana Pérez", nutricionistaJson.RootElement.GetProperty("nombre").GetString());
        Assert.Equal(especialidad, nutricionistaJson.RootElement.GetProperty("especialidadId").GetGuid());

        Assert.Equal(HttpMethod.Put, solicitudes[1].Method);
        Assert.Equal($"/api/pacientes/{paciente}", solicitudes[1].RequestUri!.AbsolutePath);
        using var pacienteJson = JsonDocument.Parse(cuerpos[1]);
        Assert.Equal("Luis García", pacienteJson.RootElement.GetProperty("nombre").GetString());
        Assert.Equal(70, pacienteJson.RootElement.GetProperty("edad").GetInt32());
        Assert.Equal(sala, pacienteJson.RootElement.GetProperty("salaId").GetGuid());
    }

    [Fact]
    public async Task Un_422_al_actualizar_lleva_los_errores_por_campo()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new StringContent(
                """{"status":422,"detail":"Los datos enviados no son válidos.","errores":{"Nombre":["El nombre es obligatorio."]}}"""),
        });

        var error = await Assert.ThrowsAsync<ApiException>(
            () => Crear(handler).ActualizarPacienteAsync(Guid.NewGuid(), new PacienteEdicionFormulario()));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, error.StatusCode);
        Assert.Equal("Los datos enviados no son válidos.", error.Message);
        Assert.Equal(["El nombre es obligatorio."], error.Errores["Nombre"]);
    }

    [Fact]
    public async Task ContarPacientesEnSalaAsync_lee_el_total_de_la_pagina_filtrada()
    {
        var sala = Guid.NewGuid();
        var paciente = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"data":[{"id":"{{paciente}}"}],"total":3,"page":1,"size":1}"""));

        var cantidad = await Crear(handler).ContarPacientesEnSalaAsync(sala);

        Assert.Equal(3, cantidad);
        Assert.Equal("/api/pacientes", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Contains($"sala={sala}", handler.Recibida.RequestUri.Query);
        Assert.Contains("size=1", handler.Recibida.RequestUri.Query);
    }

    [Fact]
    public async Task ListarSalasAsync_pide_la_ruta_y_deserializa_la_lista()
    {
        var sala = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""[{"id":"{{sala}}","nombre":"Sala 101"}]"""));

        var salas = await Crear(handler).ListarSalasAsync();

        Assert.Equal("/api/salas", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(new Sala(sala, "Sala 101"), Assert.Single(salas));
    }

    [Fact]
    public async Task Error_de_la_api_conserva_el_detail_del_problem_details()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = JsonContent.Create(new { detail = "La sala tiene pacientes asignados." }),
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarSalaAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
        Assert.Equal("La sala tiene pacientes asignados.", error.Message);
    }

    [Fact]
    public async Task Respuestas_exitosas_vacias_se_rechazan_en_consultas_y_creaciones()
    {
        var respuestas = new Queue<HttpResponseMessage>(
        [
            JsonNulo(),
            JsonNulo(),
        ]);
        var handler = new HandlerFalso(_ => respuestas.Dequeue());
        var api = Crear(handler);

        await Assert.ThrowsAsync<ApiException>(() => api.ObtenerNutricionistaAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<ApiException>(() => api.CrearSalaAsync(new SalaFormulario { Nombre = "Sala 101" }));
    }

    [Fact]
    public async Task RegistrarNutricionistaAsync_envia_la_cuenta_y_devuelve_el_id_creado()
    {
        var id = Guid.NewGuid();
        var especialidad = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().Result;
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(new { id }) };
        });

        var creado = await Crear(handler).RegistrarNutricionistaAsync(new NutricionistaNuevoFormulario
        {
            Nombre = "Ana Pérez",
            Email = "ana@centro.test",
            Password = "Segura123",
            EspecialidadId = especialidad,
        });

        Assert.Equal(id, creado);
        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/auth/registro/nutricionista", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("Ana Pérez", json.RootElement.GetProperty("nombre").GetString());
        Assert.Equal("ana@centro.test", json.RootElement.GetProperty("email").GetString());
        Assert.Equal("Segura123", json.RootElement.GetProperty("password").GetString());
        Assert.Equal(especialidad, json.RootElement.GetProperty("especialidadId").GetGuid());
    }

    [Fact]
    public async Task RegistrarPacienteAsync_envia_la_cuenta_con_edad_y_sala_y_devuelve_el_id_creado()
    {
        var id = Guid.NewGuid();
        var sala = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().Result;
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(new { id }) };
        });

        var creado = await Crear(handler).RegistrarPacienteAsync(new PacienteNuevoFormulario
        {
            Nombre = "Luis García",
            Email = "luis@centro.test",
            Password = "Segura123",
            Edad = 70,
            SalaId = sala,
        });

        Assert.Equal(id, creado);
        Assert.Equal("/api/auth/registro/paciente", handler.Recibida!.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("Luis García", json.RootElement.GetProperty("nombre").GetString());
        Assert.Equal("luis@centro.test", json.RootElement.GetProperty("email").GetString());
        Assert.Equal(70, json.RootElement.GetProperty("edad").GetInt32());
        Assert.Equal(sala, json.RootElement.GetProperty("salaId").GetGuid());
    }

    [Fact]
    public async Task Un_422_lleva_los_errores_por_campo_en_la_ApiException()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new StringContent(
                """{"status":422,"detail":"Los datos enviados no son válidos.","errores":{"Email":["El email no tiene un formato válido."],"Password":["Corta.","Débil."]}}"""),
        });

        var ex = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).RegistrarNutricionistaAsync(new NutricionistaNuevoFormulario()));

        Assert.Equal("Los datos enviados no son válidos.", ex.Message);
        Assert.Equal(["El email no tiene un formato válido."], ex.Errores["Email"]);
        Assert.Equal(["Corta.", "Débil."], ex.Errores["Password"]);
    }

    [Theory]
    [InlineData("""{"status":409,"detail":"Ya existe un usuario con ese email."}""")]
    [InlineData("""{"status":422,"detail":"x","errores":"no es un objeto"}""")]
    [InlineData("""{"status":422,"detail":"x","errores":{"Email":"no es una lista","Nombre":[1,"Válido."]}}""")]
    [InlineData("no es json")]
    [InlineData("[\"no es un objeto\"]")]
    public async Task Sin_errores_por_campo_validos_la_ApiException_no_inventa_ninguno(string contenido)
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent(contenido) });

        var ex = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).RegistrarPacienteAsync(new PacienteNuevoFormulario()));

        Assert.DoesNotContain("Email", ex.Errores.Keys);
        Assert.All(ex.Errores.Values, mensajes => Assert.All(mensajes, m => Assert.False(string.IsNullOrWhiteSpace(m))));
    }

    private static HttpResponseMessage Json(HttpRequestMessage _, string json)
        => new(HttpStatusCode.OK) { Content = JsonContent.Create(JsonDocument.Parse(json).RootElement) };

    private static HttpResponseMessage JsonNulo()
        => new(HttpStatusCode.OK) { Content = JsonContent.Create<object?>(null) };

    private sealed class HandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? Recibida { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Recibida = request;
            return Task.FromResult(responder(request));
        }
    }
}
