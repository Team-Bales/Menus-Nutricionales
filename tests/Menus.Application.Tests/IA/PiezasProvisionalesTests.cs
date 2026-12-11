using Menus.Application.IA;
using Menus.Application.IA.Orquestacion;
using Menus.Application.IA.Orquestacion.Provisionales;
using Microsoft.Extensions.Options;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas de las piezas provisionales del orquestador (#330), hasta el #326, el #328 y el #329, y del intérprete de la
/// respuesta del modelo.
/// </summary>
public sealed class PiezasProvisionalesTests
{
    private static readonly PacienteSnapshot Paciente = new() { Id = Guid.NewGuid(), Nombre = "Juan Pérez", Edad = 34, SalaId = Guid.NewGuid() };

    private static ContextoDeCaso Caso => new([Paciente], new DateOnly(2026, 11, 22));

    private static BloqueDeContexto Bloque(string fuente, string resumen) => new(fuente, 1, resumen, null);

    // ---- caché ----

    [Fact]
    public async Task La_cache_nula_nunca_encuentra_nada()
    {
        var cache = new CacheDeRespuestasIANula();
        var respuesta = new RespuestaIADto("x", [], [], [], [], true);

        await cache.GuardarAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", respuesta, CancellationToken.None);

        Assert.Null(await cache.ObtenerAsync(TareaIA.ExplicarAnalisis, ModoDeRespuesta.Llm, "entrada", CancellationToken.None));
    }

    // ---- constructor ----

    [Fact]
    public void El_constructor_restringe_al_modelo_y_pide_el_json()
    {
        var prompt = Constructor().Construir(TareaIA.SugerirAcciones, [Bloque("valoracion", "Buena (4 de 5).")], null).Prompt;

        Assert.Contains("no inventes cifras", prompt.Sistema);
        Assert.Contains("no diagnostiques", prompt.Sistema);
        Assert.Contains("«a confirmar por el nutricionista»", prompt.Sistema);
        Assert.Contains("\"recomendaciones\"", prompt.Sistema);
        Assert.Contains("versión v1", prompt.Sistema);
        Assert.Equal("Datos del caso:\n[valoracion] Buena (4 de 5).", prompt.Usuario);
    }

    [Fact]
    public void El_constructor_deja_fuera_los_bloques_que_pasan_los_topes_y_lo_avisa()
    {
        var bloques = new[] { Bloque("valoracion", new string('a', 30)), Bloque("aceptacion", new string('b', 30)), Bloque("ficha", "c") };

        var porCantidad = Constructor(maxBloques: 2).Construir(TareaIA.ExplicarAnalisis, bloques, null);
        var porTexto = Constructor(maxCaracteres: 40).Construir(TareaIA.ExplicarAnalisis, bloques, null);

        Assert.Equal(["valoracion", "aceptacion"], porCantidad.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal("Se dejó fuera la fuente «ficha» por el tope de bloques.", Assert.Single(porCantidad.Advertencias));

        // Con 40 caracteres, la aceptación no entra, pero la ficha, más corta, sí.
        Assert.Equal(["valoracion", "ficha"], porTexto.BloquesUsados.Select(b => b.Fuente));
        Assert.Equal("Se dejó fuera la fuente «aceptacion» por el tope de texto.", Assert.Single(porTexto.Advertencias));
    }

    // ---- auditor ----

    [Theory]
    [InlineData("Paciente 3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    [InlineData("El caso de juan pérez")]
    [InlineData("Tiene 34 años")]
    [InlineData("usa la clave sk-abcdef1234567890")]
    [InlineData("Authorization: Bearer abc")]
    public void El_auditor_aborta_sin_repetir_el_dato(string usuario)
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", usuario)], null).Prompt;

        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, Caso));

        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
    }

    [Fact]
    public void El_auditor_deja_pasar_un_caso_limpio_aunque_el_numero_de_la_edad_sea_una_cifra()
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("aceptacion", "Aceptó 34 de 50 ítems; 134 años no es una edad.")], null).Prompt;

        new AuditorDePrompt().Auditar(prompt, Caso);
    }

    [Theory]
    [InlineData(null)]          // nombre nulo
    [InlineData("")]            // nombre vacío
    [InlineData(" ")]           // nombre solo en blanco
    public void El_auditor_no_busca_un_nombre_nulo_vacio_o_en_blanco(string? nombre)
    {
        var sinNombre = new ContextoDeCaso([Paciente with { Nombre = nombre ?? string.Empty }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena (4 de 5).")], "de la persona").Prompt;

        new AuditorDePrompt().Auditar(prompt, sinNombre); // no debe lanzar
    }

    // ---- auditor: nombre y apellidos sueltos (#470) ----

    [Theory]
    [InlineData("juan")]           // nombre en minúsculas
    [InlineData("JUAN")]           // nombre en mayúsculas
    [InlineData("Juan")]           // nombre capitalizado
    [InlineData("pÉrez")]          // apellido con tilde y mayúsculas mixtas
    [InlineData("PÉREZ")]          // apellido en mayúsculas
    [InlineData("Perez")]          // apellido sin tilde
    public void El_auditor_detecta_nombre_o_apellido_sueltos_sin_importar_mayusculas_tildes(string parte)
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], $"El paciente {parte} consulta").Prompt;

        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, Caso));

        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
    }

    [Theory]
    [InlineData("banana")]         // "Ana" no debería bloquear "banana"
    [InlineData("juanes")]         // "Juan" no debería bloquear "juanes"
    [InlineData("pereza")]         // "Pérez" no debería bloquear "pereza"
    [InlineData("maría")]          // "María" no debería bloquear "mariano" (con tilde)
    public void El_auditor_solo_bloquea_palabras_completas_no_subcadenas(string texto)
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], texto).Prompt;

        new AuditorDePrompt().Auditar(prompt, Caso); // no debe lanzar
    }

    [Theory]
    [InlineData("de")]             // partícula "de"
    [InlineData("la")]             // partícula "la"
    [InlineData("del")]            // contracción "del"
    [InlineData("DE")]             // partícula en mayúsculas
    [InlineData("LA")]             // partícula en mayúsculas
    public void El_auditor_ignora_particulas_como_de_la(string particula)
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], $"Apellido {particula} la persona").Prompt;

        new AuditorDePrompt().Auditar(prompt, Caso); // no debe lanzar
    }

    [Fact]
    public void El_auditor_bloquea_apellido_con_particula_pero_no_la_particula_sola()
    {
        // Paciente con nombre compuesto que incluye partículas
        var pacienteConParticula = new PacienteSnapshot { Id = Guid.NewGuid(), Nombre = "García de la Cruz", Edad = 40, SalaId = Guid.NewGuid() };
        var casoConParticula = new ContextoDeCaso([pacienteConParticula], new DateOnly(2026, 11, 22));

        // "García" y "Cruz" deben bloquear (no son partículas)
        var promptG = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "García consulta").Prompt;
        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(promptG, casoConParticula));

        var promptC = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "Cruz pregunta").Prompt;
        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(promptC, casoConParticula));

        // "de" y "la" NO deben bloquear (son partículas)
        var promptDe = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "de la persona").Prompt;
        new AuditorDePrompt().Auditar(promptDe, casoConParticula); // no debe lanzar
    }

    [Fact]
    public void El_mensaje_de_error_no_repite_el_dato_encontrado()
    {
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "Juan consulta hoy").Prompt;

        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, Caso));

        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
        Assert.DoesNotContain("Juan", error.Message);
        Assert.DoesNotContain("Pérez", error.Message);
    }

    [Fact]
    public void El_auditor_funciona_con_multiples_pacientes_en_el_caso()
    {
        var otro = new PacienteSnapshot { Id = Guid.NewGuid(), Nombre = "María González", Edad = 28, SalaId = Guid.NewGuid() };
        var casoMulti = new ContextoDeCaso([Paciente, otro], new DateOnly(2026, 11, 22));

        // Debería bloquear por "María"
        var promptM = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "María pregunta").Prompt;
        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(promptM, casoMulti));

        // Debería bloquear por "González"
        var promptG = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "González pregunta").Prompt;
        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(promptG, casoMulti));
    }

    [Theory]
    [InlineData("de la")]
    [InlineData("DE LA")]
    [InlineData("los las y von")]
    public void El_auditor_no_bloquea_cuando_el_nombre_solo_tiene_particulas(string nombre)
    {
        // Sin partes significativas no hay nada que buscar.
        var caso = new ContextoDeCaso([Paciente with { Nombre = nombre }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "de la persona").Prompt;

        new AuditorDePrompt().Auditar(prompt, caso); // no debe lanzar
    }

    [Theory]
    [InlineData("A")]
    [InlineData("a")]
    public void El_auditor_bloquea_un_nombre_de_una_letra_como_palabra_completa(string inicial)
    {
        var caso = new ContextoDeCaso([Paciente with { Nombre = $"Juan {inicial} Pérez" }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], $"la inicial {inicial} va aquí").Prompt;

        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, caso));
    }

    [Theory]
    [InlineData("O'Brien")]    // apórafo: metacaracter de regex si no se escapa
    [InlineData("A.B")]        // punto: sin escapar, coincide con cualquier carácter
    public void El_auditor_escapa_caracteres_especiales_del_apellido(string apellido)
    {
        var caso = new ContextoDeCaso([Paciente with { Nombre = $"Juan {apellido}" }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], $"El paciente {apellido} consulta").Prompt;

        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, caso));
    }

    [Fact]
    public void El_auditor_no_confunde_el_punto_de_un_apellido_con_cualquier_caracter()
    {
        // Sin Regex.Escape, "A.B" caería también con "AxB".
        var caso = new ContextoDeCaso([Paciente with { Nombre = "Juan A.B" }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "AxB consulta").Prompt;

        new AuditorDePrompt().Auditar(prompt, caso); // no debe lanzar
    }

    // ---- auditor: review Heily #495 ----

    // Issue 1: apellidos NO deben buscarse en bloques de datos (ítems, dietas).
    // El nombre completo SÍ sigue prohibido en todo el prompt.
    // Aquí probamos que un apellido suelto en un bloque de datos NO bloquea.
    [Fact]
    public void El_auditor_no_bloquea_por_apellido_suelto_en_bloque_de_datos()
    {
        // Paciente "Ana Blanco", bloque de datos menciona "Arroz blanco" (ítem de menú)
        var caso = new ContextoDeCaso([Paciente with { Nombre = "Ana Blanco" }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Arroz blanco con pollo")], null).Prompt;

        new AuditorDePrompt().Auditar(prompt, caso); // no debe lanzar

        // La misma palabra en la pregunta libre sí aborta.
        var pregunta = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "Arroz blanco con pollo").Prompt;
        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(pregunta, caso));
    }

    // Issue 1b: la ñ no debe perder su identidad (ñ ≠ n con tilde).
    // "Peña" normalizado NO debe ser "pena".
    [Fact]
    public void El_auditor_preserva_la_eñe_no_la_convierte_en_n()
    {
        // Paciente "Juan Peña", texto libre dice "vale la pena"
        var caso = new ContextoDeCaso([Paciente with { Nombre = "Juan Peña" }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], "vale la pena intentarlo").Prompt;

        new AuditorDePrompt().Auditar(prompt, caso); // no debe lanzar
    }

    // Issue 2: regresión en sala - "Sala B (norte)" debe detectarse.
    // \b no cierra después de paréntesis; comportamiento original era Contains simple.
    [Fact]
    public void El_auditor_detecta_sala_con_parentesis_como_antes()
    {
        var sala = "Sala B (norte)";
        var pacienteConSala = new PacienteSnapshot { Id = Guid.NewGuid(), Nombre = "Juan Pérez", Edad = 34, SalaId = Guid.NewGuid(), SalaNombre = sala };
        var caso = new ContextoDeCaso([pacienteConSala], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", $"El paciente está en {sala} hoy")], null).Prompt;

        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
    }

    // Issue 2b: buscar otros caracteres no alfanuméricos al final de nombre de sala con mismo problema
    [Theory]
    [InlineData("Sala B (sur)")]
    [InlineData("Sala 1 [norte]")]
    [InlineData("UCI-Coronaria")]
    [InlineData("Planta 2ª")]
    public void El_auditor_detecta_sala_con_varios_caracteres_no_alfanumericos(string sala)
    {
        var pacienteConSala = new PacienteSnapshot { Id = Guid.NewGuid(), Nombre = "Juan Pérez", Edad = 34, SalaId = Guid.NewGuid(), SalaNombre = sala };
        var caso = new ContextoDeCaso([pacienteConSala], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", $"Ingreso en {sala} confirmado")], null).Prompt;

        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
    }

    // Issue 3: nombre compuesto "Ana-María" debe separarse por guion (y apóstrofo).
    [Theory]
    [InlineData("Ana-María")]
    [InlineData("Ana María")]  // control: espacio ya funciona
    [InlineData("O'Brien")]
    [InlineData("D'Angelo")]
    public void El_auditor_separa_partes_por_guion_y_apostrofo(string nombre)
    {
        var caso = new ContextoDeCaso([Paciente with { Nombre = $"{nombre} López" }], new DateOnly(2026, 11, 22));
        // La primera parte del nombre compuesto debe bloquear
        var primeraParte = nombre.Split(['-', '\'']).First();
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Buena")], $"{primeraParte} consulta hoy").Prompt;

        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, caso));
    }

    // Issue 3b: el nombre completo compuesto SÍ debe bloquear en todo el prompt
    [Fact]
    public void El_auditor_bloquea_nombre_completo_compuesto_en_todo_el_prompt()
    {
        var caso = new ContextoDeCaso([Paciente with { Nombre = "Ana-María López" }], new DateOnly(2026, 11, 22));
        var prompt = Constructor().Construir(TareaIA.ExplicarAnalisis, [Bloque("valoracion", "Paciente Ana-María López ingresa")], null).Prompt;

        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(prompt, caso));
    }

    // ---- intérprete ----

    [Fact]
    public void El_interprete_lee_el_json_aunque_venga_entre_texto_o_en_un_bloque_de_codigo()
    {
        var interpretacion = InterpreteDeRespuesta.Interpretar("""
            Aquí va:
            ```json
            {"Resumen": " Bien ", "secciones": [{"titulo": "Uno", "texto": "A"}, {"titulo": "Vacía", "texto": ""}, 3], "recomendaciones": ["R1", "", 7]}
            ```
            """);

        Assert.True(interpretacion.FormatoEsperado);
        Assert.Equal("Bien", interpretacion.Resumen);
        Assert.Equal(["Uno"], interpretacion.Secciones.Select(s => s.Titulo));
        Assert.Equal(["R1"], interpretacion.Recomendaciones);
        Assert.Equal("Bien\nUno\nA\nR1", interpretacion.TextoVisible);
    }

    [Fact]
    public void El_interprete_ignora_lo_que_no_tiene_el_tipo_esperado()
    {
        var interpretacion = InterpreteDeRespuesta.Interpretar(
            """{"resumen": "Bien", "secciones": {"a": 1}, "recomendaciones": "no es lista", "otra": [{"texto": "x"}]}""");
        var sinTitulo = InterpreteDeRespuesta.Interpretar("""{"resumen": "Bien", "secciones": [{"texto": "Solo texto"}, {"titulo": "Sin texto"}]}""");

        Assert.True(interpretacion.FormatoEsperado);
        Assert.Empty(interpretacion.Secciones);
        Assert.Empty(interpretacion.Recomendaciones);
        Assert.Equal(string.Empty, Assert.Single(sinTitulo.Secciones).Titulo);
    }

    [Fact]
    public void Un_resumen_que_no_es_texto_no_es_el_formato_pedido()
        => Assert.False(InterpreteDeRespuesta.Interpretar("""{"resumen": 5}""").FormatoEsperado);

    [Theory]
    [InlineData("Solo texto, sin JSON.")]
    [InlineData("{ esto no es json }")]
    [InlineData("""{"secciones": []}""")]
    [InlineData("""{"resumen": ""}""")]
    [InlineData("""["resumen"]""")]
    public void Sin_el_json_pedido_el_texto_entero_va_al_resumen(string texto)
    {
        var interpretacion = InterpreteDeRespuesta.Interpretar($"  {texto}  ");

        Assert.False(interpretacion.FormatoEsperado);
        Assert.Equal(texto, interpretacion.Resumen);
        Assert.Empty(interpretacion.Secciones);
        Assert.Empty(interpretacion.Recomendaciones);
    }

    private static ConstructorDePrompt Constructor(int maxBloques = 4, int maxCaracteres = 6000)
        => new(Options.Create(new IAOptions { MaxBloques = maxBloques, MaxCaracteresDeContexto = maxCaracteres }));
}
