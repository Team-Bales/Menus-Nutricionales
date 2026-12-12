using System.Net;
using System.Security.Claims;
using Menus.Client.Services;
using Menus.Client.Tests.Pages;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de la confirmación de jefatura contra la API (#558).</summary>
public sealed class JefaturaVigenteTests
{
    [Fact]
    public async Task Sin_claim_de_jefe_no_consulta_y_devuelve_falso()
    {
        var administracion = new AdministracionApiFalsa();

        var esJefe = await JefaturaVigente.ConfirmarAsync(Usuario(jefe: false, entidad: AdministracionApiFalsa.NutricionistaId), administracion);

        Assert.False(esJefe);
        Assert.Null(administracion.NutricionistaConsultado);
    }

    [Fact]
    public async Task Con_claim_de_jefe_pero_sin_entidad_no_consulta_y_devuelve_falso()
    {
        var administracion = new AdministracionApiFalsa();

        var esJefe = await JefaturaVigente.ConfirmarAsync(Usuario(jefe: true, entidad: null), administracion);

        Assert.False(esJefe);
        Assert.Null(administracion.NutricionistaConsultado);
    }

    [Fact]
    public async Task Con_entidad_que_no_es_guid_no_consulta_y_devuelve_falso()
    {
        var administracion = new AdministracionApiFalsa();
        var usuario = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, RolesDeUsuario.Nutricionista),
             new Claim(RolesDeUsuario.JefeNutricion, bool.TrueString),
             new Claim(ClaimsDeSesion.EntidadId, "no-es-un-guid")], "prueba"));

        var esJefe = await JefaturaVigente.ConfirmarAsync(usuario, administracion);

        Assert.False(esJefe);
        Assert.Null(administracion.NutricionistaConsultado);
    }

    [Fact]
    public async Task Consulta_al_nutricionista_de_la_sesion_y_devuelve_su_jefatura_actual()
    {
        var administracion = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, []),
        };

        var esJefe = await JefaturaVigente.ConfirmarAsync(Usuario(jefe: true, entidad: AdministracionApiFalsa.NutricionistaId), administracion);

        Assert.True(esJefe);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, administracion.NutricionistaConsultado);
    }

    [Fact]
    public async Task Si_la_consulta_falla_devuelve_null_no_se_pudo_comprobar()
    {
        var administracion = new AdministracionApiFalsa
        {
            Error = new ApiException(HttpStatusCode.InternalServerError, "Error."),
        };

        var esJefe = await JefaturaVigente.ConfirmarAsync(Usuario(jefe: true, entidad: AdministracionApiFalsa.NutricionistaId), administracion);

        Assert.Null(esJefe);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, administracion.NutricionistaConsultado);
    }

    [Fact]
    public async Task Una_consulta_cancelada_se_propaga_en_lugar_de_tragarse()
    {
        var cts = new CancellationTokenSource();
        cts.Cancel();
        var administracion = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, []),
        };

        var ex = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            JefaturaVigente.ConfirmarAsync(Usuario(jefe: true, entidad: AdministracionApiFalsa.NutricionistaId), administracion, cts.Token));
    }

    private static ClaimsPrincipal Usuario(bool jefe, Guid? entidad)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, RolesDeUsuario.Nutricionista) };
        if (jefe)
        {
            claims.Add(new Claim(RolesDeUsuario.JefeNutricion, bool.TrueString));
        }

        if (entidad is { } id)
        {
            claims.Add(new Claim(ClaimsDeSesion.EntidadId, id.ToString()));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
    }
}
