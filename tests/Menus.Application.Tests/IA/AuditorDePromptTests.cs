using Menus.Application.IA;
using Menus.Application.IA.Orquestacion;

namespace Menus.Application.Tests.IA;

/// <summary>
/// Pruebas del auditor de prompt definitivo (#326, <see cref="AuditorDePrompt"/>): casos limpios, abortos por
/// nombre, sala, edad exacta, GUID y claves, con variantes de mayúsculas y mensaje neutro.
/// </summary>
public sealed class AuditorDePromptTests
{
    private static readonly PacienteSnapshot Paciente = new()
    {
        Id = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6"),
        Nombre = "Juan Pérez",
        Edad = 34,
        SalaId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        SalaNombre = "Sala 3B",
    };

    private static ContextoDeCaso Caso => new([Paciente], new DateOnly(2026, 11, 22));

    private static PromptIA Prompt(string usuario) => new(
        "Sistema del caso.",
        "Datos del caso:\n[valoracion] Buena (4 de 5).\n" + usuario);

    [Theory]
    [InlineData("juan pérez")]
    [InlineData("JUAN PÉREZ")]
    [InlineData("El informe de Juan Pérez está aquí")]
    public void Aborta_por_nombre_de_paciente_sin_distinguir_mayusculas(string usuario)
    {
        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(Prompt(usuario), Caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
        Assert.DoesNotContain("Juan Pérez", error.Message);
    }

    [Theory]
    [InlineData("Sala 3B")]
    [InlineData("sala 3b")]
    [InlineData("está en la SALA 3B del hospital")]
    public void Aborta_por_sala_del_paciente_sin_distinguir_mayusculas(string usuario)
    {
        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(Prompt(usuario), Caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
        Assert.DoesNotContain("Sala 3B", error.Message);
    }

    [Theory]
    [InlineData("3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    [InlineData("3FA85F64-5717-4562-B3FC-2C963F66AFA6")]
    [InlineData("Guid 3fa85f64-5717-4562-b3fc-2c963f66afa6 en el texto")]
    public void Aborta_por_cualquier_guid(string usuario)
    {
        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(Prompt(usuario), Caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
        Assert.DoesNotContain("3fa85f64", error.Message);
    }

    [Theory]
    [InlineData("Tiene 34 años")]
    [InlineData("edad: 34 años")]
    [InlineData("Tiene 34 AÑOS")]
    public void Aborta_por_edad_exacta_en_forma_N_anos(string usuario)
    {
        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(Prompt(usuario), Caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
    }

    [Fact]
    public void No_aborta_por_la_edad_como_cifra_suelta_nor_con_limite_de_digitos()
    {
        // «34» suelto es una cifra legítima del bloque; «134 años» no es la edad exacta (34) de este paciente.
        new AuditorDePrompt().Auditar(Prompt("Aceptó 34 de 50 ítems"), Caso);
        new AuditorDePrompt().Auditar(Prompt("134 años no es la edad de nadie"), Caso);
    }

    [Theory]
    [InlineData("sk-abcdef1234567890")]
    [InlineData("SK-ABCDEF1234567890")]
    [InlineData("Bearer abc123")]
    [InlineData("bearer abc123")]
    [InlineData("Authorization: Bearer token")]
    [InlineData("authorization")]
    public void Aborta_por_forma_de_clave_o_token(string usuario)
    {
        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(Prompt(usuario), Caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
        Assert.DoesNotContain("sk-", error.Message);
        Assert.DoesNotContain("Bearer", error.Message);
        Assert.DoesNotContain("Authorization", error.Message);
    }

    [Fact]
    public void Caso_limpio_pasa_aunque_haya_cifras_de_bloques_y_edades_cercanas()
    {
        new AuditorDePrompt().Auditar(
            Prompt("Aceptó el 57 % (4 de 7); la valoración fue 4 de 5; 134 años no es una edad."), Caso);
    }

    [Fact]
    public void Mensaje_es_neutro_y_no_repite_ningun_valor_detectado()
    {
        var error = Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(Prompt("Juan Pérez"), Caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
        Assert.DoesNotContain("Juan", error.Message);
        Assert.DoesNotContain("Pérez", error.Message);
        Assert.DoesNotContain("Sala 3B", error.Message);
        Assert.DoesNotContain("34", error.Message);
    }

    [Fact]
    public void Audita_sistema_y_usuario_incluida_la_pregunta_del_nutricionista()
    {
        var nombreEnSistema = new PromptIA("Nombre del paciente: Juan Pérez", "Datos del caso:\n[valoracion] Buena (4 de 5).");
        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(nombreEnSistema, Caso));

        var nombreEnPregunta = new PromptIA(
            "Sistema limpio.",
            "Datos del caso:\n[valoracion] Buena (4 de 5).\nPregunta del nutricionista: ¿Qué le pasa a Juan Pérez?");
        Assert.Throws<AsistenteIANoDisponibleException>(() => new AuditorDePrompt().Auditar(nombreEnPregunta, Caso));
    }

    [Fact]
    public void No_aborta_si_nombre_y_sala_están_en_blanco_en_el_caso()
    {
        var sinDatos = new ContextoDeCaso([Paciente with { Nombre = " ", SalaNombre = " " }], new DateOnly(2026, 11, 22));
        new AuditorDePrompt().Auditar(Prompt("Juan Pérez"), sinDatos);
    }

    [Fact]
    public void Lanza_ArgumentNullException_si_prompt_es_nulo()
        => Assert.Throws<ArgumentNullException>(() => new AuditorDePrompt().Auditar(null!, Caso));

    [Fact]
    public void Lanza_ArgumentNullException_si_caso_es_nulo()
        => Assert.Throws<ArgumentNullException>(() => new AuditorDePrompt().Auditar(Prompt("algo"), null!));

    [Fact]
    public void Aborta_por_dato_de_segundo_paciente_del_mismo_caso()
    {
        var otro = Paciente with
        {
            Id = Guid.Parse("4fa85f64-5717-4562-b3fc-2c963f66afa6"),
            Nombre = "María García",
            Edad = 41,
            SalaNombre = "Sala 4C",
        };
        var casoConDosPacientes = new ContextoDeCaso([Paciente, otro], new DateOnly(2026, 11, 22));

        var error = Assert.Throws<AsistenteIANoDisponibleException>(
            () => new AuditorDePrompt().Auditar(Prompt("María García"), casoConDosPacientes));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
    }

    [Fact]
    public void No_aborta_por_edad_negativa_el_dominio_no_la_considera_edad_de_paciente()
    {
        // Edad >= 0 es la guardia del auditor: una edad negativa nunca es la «edad exacta» de un paciente.
        var datoInvalido = Paciente with { Edad = -1 };
        var caso = new ContextoDeCaso([datoInvalido], new DateOnly(2026, 11, 22));
        new AuditorDePrompt().Auditar(Prompt("-1 años"), caso);
    }

    [Fact]
    public void No_aborta_por_cero_anos_en_otro_contexto_cuando_la_edad_del_paciente_es_cero()
    {
        // Falso positivo del issue #455: con Edad = 0 el auditor buscaba «0 años» en cualquier sitio,
        // así que un prompt limpio con «0 años» en otro contexto (una cantidad, una antigüedad...) abortaba.
        // Edad 0 no se trata como edad exacta del paciente, así que no se busca.
        var bebe = Paciente with { Edad = 0 };
        var caso = new ContextoDeCaso([bebe], new DateOnly(2026, 11, 22));
        new AuditorDePrompt().Auditar(Prompt("Antigüedad del nutricionista: 0 años"), caso);
    }

    [Fact]
    public void No_aborta_por_edad_cero_incluso_si_el_prompt_dice_cero_anos()
    {
        // Con edad 0 el auditor no busca «0 años»: ni siquiera la edad del paciente escrita así aborta.
        var bebe = Paciente with { Edad = 0 };
        var caso = new ContextoDeCaso([bebe], new DateOnly(2026, 11, 22));
        new AuditorDePrompt().Auditar(Prompt("Tiene 0 años"), caso);
    }

    [Theory]
    [InlineData(34)]
    [InlineData(1)]
    [InlineData(12)]
    public void Aborta_por_edad_exacta_real_del_paciente_en_forma_N_anos(int edadReal)
    {
        // La edad real distinta de cero sigue detectándose en forma «N años» con límite de dígitos.
        var paciente = Paciente with { Edad = edadReal };
        var caso = new ContextoDeCaso([paciente], new DateOnly(2026, 11, 22));
        var error = Assert.Throws<AsistenteIANoDisponibleException>(
            () => new AuditorDePrompt().Auditar(Prompt($"Tiene {edadReal} años"), caso));
        Assert.Equal(AuditorDePrompt.Mensaje, error.Message);
    }
}
