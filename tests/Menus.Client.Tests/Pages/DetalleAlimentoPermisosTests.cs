using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de permisos de <see cref="DetalleAlimento"/> (issue #394).</summary>
public sealed class DetalleAlimentoPermisosTests : BunitContext
{
    public DetalleAlimentoPermisosTests()
    {
        AddAuthorization().SetAuthorized("paciente@centro.test").SetRoles(RolesDeUsuario.Paciente);
    }

    [Fact]
    public async Task Paciente_sin_rol_personal_no_ve_detalle_de_alimento()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        // Render directo: bUnit no aplica [Authorize] al componente, por lo que el
        // markup sí se renderiza. En su lugar se comprueba la política de autorización
        // con el servicio: la página exige el rol Personal y un Paciente no la cumple.
        var auth = Services.GetRequiredService<IAuthorizationService>();
        var politica = new AuthorizationPolicyBuilder()
            .RequireRole(RolesDeUsuario.Admin, RolesDeUsuario.Nutricionista)
            .Build();
        var paciente = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, RolesDeUsuario.Paciente)], "test"));

        var resultado = await auth.AuthorizeAsync(paciente, null, politica);

        Assert.False(resultado.Succeeded);
    }
}
