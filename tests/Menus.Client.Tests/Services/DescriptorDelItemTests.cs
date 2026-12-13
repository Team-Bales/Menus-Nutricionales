using System.Security.Claims;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="DescriptorDelItem"/>: RS-02 en el cliente (#518).</summary>
public sealed class DescriptorDelItemTests
{
    private static readonly Guid Nutricionista = Guid.Parse("dddddddd-0000-0000-0000-000000000001");

    private static ClaimsPrincipal Usuario(string rol, string? entidadId)
    {
        List<Claim> claims = [new(ClaimTypes.Role, rol)];
        if (entidadId is not null)
        {
            claims.Add(new Claim(ClaimsDeSesion.EntidadId, entidadId));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
    }

    [Fact]
    public void Un_nutricionista_con_entidad_id_es_el_de_la_sesion()
        => Assert.Equal(Nutricionista, DescriptorDelItem.NutricionistaDeLaSesion(Usuario(RolesDeUsuario.Nutricionista, Nutricionista.ToString())));

    [Theory]
    [InlineData(RolesDeUsuario.Admin, "dddddddd-0000-0000-0000-000000000001")]
    [InlineData(RolesDeUsuario.Paciente, "dddddddd-0000-0000-0000-000000000001")]
    [InlineData(RolesDeUsuario.Nutricionista, null)]
    [InlineData(RolesDeUsuario.Nutricionista, "no-es-un-guid")]
    public void Sin_rol_de_nutricionista_o_sin_entidad_valida_no_hay_nutricionista(string rol, string? entidadId)
        => Assert.Null(DescriptorDelItem.NutricionistaDeLaSesion(Usuario(rol, entidadId)));

    [Fact]
    public void Es_descriptor_solo_si_coincide_con_quien_describio_el_item()
    {
        Assert.True(DescriptorDelItem.EsDescriptor(Nutricionista, Nutricionista));
        Assert.False(DescriptorDelItem.EsDescriptor(Guid.NewGuid(), Nutricionista));
        Assert.False(DescriptorDelItem.EsDescriptor(null, Nutricionista));
    }
}
