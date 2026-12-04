using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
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
    public void Paciente_sin_rol_personal_no_ve_detalle_de_alimento()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetalleAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));

        // El atributo [Authorize(Roles = RolesDeUsuario.Personal)] filtra al Paciente.
        cut.WaitForAssertion(() => Assert.DoesNotContain("Avena", cut.Markup));
    }
}
