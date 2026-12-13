using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Menus.Api.Tests;
using Menus.Application.Comun;
using Menus.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Api.Tests.Controladores;

/// <summary>
/// El cuerpo de generación automática rechaza una estrategia fuera de rango con 400, no con 500
/// (hallazgo MEDIO de la revisión de #563): <c>estrategia: 99</c> (entero) y <c>estrategia: "99"</c> (cadena)
/// no son valores de enum válidos y se rechazan al enlazar el cuerpo, antes de llegar al caso de uso.
/// La cadena numérica era aceptada por <see cref="Enum.TryParse"/> sin comprobar si el valor está definido.
/// </summary>
public sealed class EstrategiaInvalidaEnGeneracionTests
{
    [Fact]
    public async Task Estrategia_entera_fuera_de_rango_devuelve_400_y_no_llega_al_caso_de_uso()
    {
        var despachador = new DespachadorFalso { Resultado = new IdCreadoDto(Guid.NewGuid()) };
        await using var api = ApiEnMemoria.Crear()
            .WithWebHostBuilder(b => b.ConfigureTestServices(s =>
                s.AddScoped<IDespachador>(_ => despachador)));

        var dietaId = Guid.NewGuid();
        var json = """{"cantidadTotalAlimentos":10,"distribucion":[],"gruposNutricionalesIds":[],"estrategia":99}""";

        using var respuesta = await EnviarAsync(api, HttpMethod.Post, $"/api/dietas/{dietaId}/menus/generacion-automatica", json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Null(despachador.Recibida); // no llegó al caso de uso
    }

    [Fact]
    public async Task Estrategia_texto_fuera_de_rango_devuelve_400_y_no_llega_al_caso_de_uso()
    {
        var despachador = new DespachadorFalso { Resultado = new IdCreadoDto(Guid.NewGuid()) };
        await using var api = ApiEnMemoria.Crear()
            .WithWebHostBuilder(b => b.ConfigureTestServices(s =>
                s.AddScoped<IDespachador>(_ => despachador)));

        var dietaId = Guid.NewGuid();
        var json = """{"cantidadTotalAlimentos":10,"distribucion":[],"gruposNutricionalesIds":[],"estrategia":"99"}""";

        using var respuesta = await EnviarAsync(api, HttpMethod.Post, $"/api/dietas/{dietaId}/menus/generacion-automatica", json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Null(despachador.Recibida); // no llegó al caso de uso
    }

    private static async Task<HttpResponseMessage> EnviarAsync(
        WebApplicationFactory<Program> api,
        HttpMethod metodo,
        string ruta,
        string? cuerpo)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Nutricionista, Guid.NewGuid()));
        if (cuerpo is not null)
        {
            peticion.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");
        }

        return await api.CreateClient().SendAsync(peticion);
    }
}
