using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Menus.Api.Tests;
using Menus.Application.Catalogo.Dietas;
using Menus.Application.Catalogo.Dietas.AgregarGrupoDieta;
using Menus.Application.Comun;
using Menus.Domain.Nomenclators;
using Menus.Domain;

namespace Menus.Api.Tests.Controladores;

/// <summary>Contrato de <see cref="TipoCobertura"/> en los endpoints de dietas: viaja como n&uacute;mero en ambos sentidos.</summary>
/// <remarks>
/// Pruebas de ida y vuelta que protegen el contrato tras quitar el conversor global de enums de Program.cs
/// (hallazgo de la revisión de #563): el cliente Blazor envía y lee "tipo" como entero (0 = Requerido, 1 =
/// Restringido), y la API debe seguir aceptándolo. Con el conversor global reintroducido, las peticiones con
/// "tipo":0/1 devuelven 400 y las respuestas devuelven "tipo" como texto, por lo que estas pruebas fallan.
/// </remarks>
public sealed class TipoCoberturaEnDietasTests
{
    public static IEnumerable<object[]> TiposValidos =>
    [
        new object[] { 0, TipoCobertura.Requerido },
        new object[] { 1, TipoCobertura.Restringido },
    ];

    [Theory]
    [MemberData(nameof(TiposValidos))]
    public async Task AgregarGrupo_acepta_tipo_numerico(int tipoEnJson, TipoCobertura esperado)
    {
        var despachador = new DespachadorFalso();
        await using var api = ApiEnMemoria.Crear()
            .WithWebHostBuilder(b => b.ConfigureTestServices(s =>
                s.AddScoped<IDespachador>(_ => despachador)));

        var dietaId = Guid.NewGuid();
        var grupoId = Guid.NewGuid();
        var json = $$"""{"grupoNutricionalId":"{{grupoId}}","tipo":{{tipoEnJson}}}""";

        using var respuesta = await EnviarAsync(api, HttpMethod.Post, $"/api/dietas/{dietaId}/grupos", json, RolesUsuario.Admin);

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        var comando = Assert.IsType<AgregarGrupoDietaCommand>(despachador.Recibida);
        Assert.Equal(dietaId, comando.DietaId);
        Assert.Equal(grupoId, comando.GrupoNutricionalId);
        Assert.Equal(esperado, comando.Tipo);
    }

    [Fact]
    public async Task ObtenerDieta_devuelve_tipo_como_numero()
    {
        var grupoId = Guid.NewGuid();
        var despachador = new DespachadorFalso
        {
            Resultado = new DietaDto(
                Guid.NewGuid(),
                "Basal",
                Guid.NewGuid(),
                [new GrupoCubiertoDto(grupoId, TipoCobertura.Restringido)],
                [])
        };
        await using var api = ApiEnMemoria.Crear()
            .WithWebHostBuilder(b => b.ConfigureTestServices(s =>
                s.AddScoped<IDespachador>(_ => despachador)));

        using var respuesta = await EnviarAsync(api, HttpMethod.Get, $"/api/dietas/{Guid.NewGuid()}", null, RolesUsuario.Nutricionista);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("\"grupoNutricionalId\"", cuerpo);
        Assert.Contains("\"tipo\":1", cuerpo);
    }

    private static async Task<HttpResponseMessage> EnviarAsync(WebApplicationFactory<Program> api, HttpMethod metodo, string ruta, string? cuerpo, string rol)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(rol, Guid.NewGuid()));
        if (cuerpo is not null)
        {
            peticion.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");
        }

        return await api.CreateClient().SendAsync(peticion);
    }
}
