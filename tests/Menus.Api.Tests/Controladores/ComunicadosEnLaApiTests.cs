using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Menus.Application.Comun;
using Menus.Application.Comunicados;
using Menus.Domain;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Api.Tests.Controladores;

/// <summary>
/// Los comunicados con la API entera en memoria (#513): el controlador anuncia 422 en publicar y editar, y el
/// validador de aplicación debe responderlo antes de que el caso de uso se ejecute.
/// </summary>
public sealed class ComunicadosEnLaApiTests
{
    [Fact]
    public async Task Publicar_con_titulo_vacio_responde_422_sin_llegar_al_caso_de_uso()
    {
        var publicar = new PublicarFalso();
        await using var api = Api(s => s.AddScoped<IHandler<PublicarComunicadoCommand, IdCreadoDto>>(_ => publicar));

        using var respuesta = await EnviarAsync(
            api, HttpMethod.Post, "/api/comunicados", """{"titulo":"","texto":"X","destinatario":"Todos"}""");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Null(publicar.Recibida);
    }

    [Fact]
    public async Task Publicar_con_destinatario_invalido_responde_422_sin_llegar_al_caso_de_uso()
    {
        var publicar = new PublicarFalso();
        await using var api = Api(s => s.AddScoped<IHandler<PublicarComunicadoCommand, IdCreadoDto>>(_ => publicar));

        using var respuesta = await EnviarAsync(
            api, HttpMethod.Post, "/api/comunicados", """{"titulo":"T","texto":"X","destinatario":"Nadie"}""");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Null(publicar.Recibida);
    }

    [Fact]
    public async Task Editar_con_texto_vacio_responde_422_sin_llegar_al_caso_de_uso()
    {
        var editar = new EditarFalso();
        await using var api = Api(s => s.AddScoped<IHandler<EditarComunicadoCommand, Unidad>>(_ => editar));

        using var respuesta = await EnviarAsync(
            api, HttpMethod.Put, $"/api/comunicados/{Guid.NewGuid()}",
            """{"titulo":"T","texto":"","destinatario":"Todos"}""");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Null(editar.Recibida);
    }

    [Fact]
    public async Task Listar_con_recientes_3_llega_al_caso_de_uso()
    {
        var listar = new ListarFalso();
        await using var api = Api(s => s.AddScoped<IHandler<ListarComunicadosQuery, IReadOnlyList<ComunicadoDto>>>(_ => listar));
        var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Admin, Guid.NewGuid()));

        using var respuesta = await cliente.GetAsync("/api/comunicados?recientes=3");

        respuesta.EnsureSuccessStatusCode();
        Assert.Equal(new ListarComunicadosQuery(3), listar.Recibida);
    }

    [Fact]
    public async Task Listar_con_recientes_cero_responde_422_sin_llegar_al_caso_de_uso()
    {
        var listar = new ListarFalso();
        await using var api = Api(s => s.AddScoped<IHandler<ListarComunicadosQuery, IReadOnlyList<ComunicadoDto>>>(_ => listar));
        var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Admin, Guid.NewGuid()));

        using var respuesta = await cliente.GetAsync("/api/comunicados?recientes=0");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Null(listar.Recibida);
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Api(Action<IServiceCollection> servicios)
        => ApiEnMemoria.Crear().WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios));

    private static async Task<HttpResponseMessage> EnviarAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> api,
        HttpMethod metodo,
        string ruta,
        string cuerpo)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiEnMemoria.Token(RolesUsuario.Admin, Guid.NewGuid()));
        peticion.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        return await api.CreateClient().SendAsync(peticion);
    }

    /// <summary>Guarda el comando recibido; el validador debe impedir que se le llame con entradas inválidas.</summary>
    private sealed class PublicarFalso : IHandler<PublicarComunicadoCommand, IdCreadoDto>
    {
        public PublicarComunicadoCommand? Recibida { get; private set; }

        public Task<IdCreadoDto> HandleAsync(PublicarComunicadoCommand solicitud, CancellationToken ct)
        {
            Recibida = solicitud;
            return Task.FromResult(new IdCreadoDto(Guid.NewGuid()));
        }
    }

    /// <summary>Guarda el comando recibido; el validador debe impedir que se le llame con entradas inválidas.</summary>
    private sealed class EditarFalso : IHandler<EditarComunicadoCommand, Unidad>
    {
        public EditarComunicadoCommand? Recibida { get; private set; }

        public Task<Unidad> HandleAsync(EditarComunicadoCommand solicitud, CancellationToken ct)
        {
            Recibida = solicitud;
            return Task.FromResult(Unidad.Valor);
        }
    }

    /// <summary>Guarda la consulta recibida; el validador debe impedir que se le llame con <c>recientes</c> inválido.</summary>
    private sealed class ListarFalso : IHandler<ListarComunicadosQuery, IReadOnlyList<ComunicadoDto>>
    {
        public ListarComunicadosQuery? Recibida { get; private set; }

        public Task<IReadOnlyList<ComunicadoDto>> HandleAsync(ListarComunicadosQuery solicitud, CancellationToken ct)
        {
            Recibida = solicitud;
            return Task.FromResult<IReadOnlyList<ComunicadoDto>>([]);
        }
    }
}
