using Bunit;
using Menus.Client.Administracion;
using Menus.Client.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Menus.Client.Tests.Shared;

/// <summary>Pruebas de <see cref="ErroresDeLaApi"/>: los errores 422 de la API junto a cada campo (#389).</summary>
public sealed class ErroresDeLaApiTests : BunitContext
{
    private static readonly Dictionary<string, string[]> ErrorDelCorreo = new() { ["Email"] = ["El correo ya existe."] };

    [Fact]
    public void Fuera_de_un_formulario_lanza_una_excepcion_clara()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Render<ErroresDeLaApi>());

        Assert.Contains("EditForm", ex.Message);
    }

    [Fact]
    public void Pone_cada_mensaje_en_su_campo_e_ignora_los_que_no_son_del_modelo()
    {
        var contexto = new EditContext(new NutricionistaNuevoFormulario());

        Renderizar(contexto, new Dictionary<string, string[]> { ["Email"] = ["El correo ya existe."], ["Otro"] = ["Se ignora."] });

        Assert.Equal(["El correo ya existe."], contexto.GetValidationMessages(contexto.Field("Email")));
        Assert.Equal(["El correo ya existe."], contexto.GetValidationMessages());
    }

    [Fact]
    public void Sin_errores_nuevos_quita_los_anteriores()
    {
        var contexto = new EditContext(new NutricionistaNuevoFormulario());
        var cut = Renderizar(contexto, ErrorDelCorreo);

        cut.Render(ps => ps
            .Add(p => p.Value, contexto)
            .Add(p => p.ChildContent, (RenderFragment)(b => Errores(b, null))));

        Assert.Empty(contexto.GetValidationMessages());
    }

    [Fact]
    public void Volver_a_pintar_con_los_mismos_errores_no_repone_los_que_ya_se_corrigieron()
    {
        var contexto = new EditContext(new NutricionistaNuevoFormulario());
        var cut = Renderizar(contexto, ErrorDelCorreo);
        contexto.NotifyFieldChanged(contexto.Field("Email"));

        cut.Render(ps => ps
            .Add(p => p.Value, contexto)
            .Add(p => p.ChildContent, (RenderFragment)(b => Errores(b, ErrorDelCorreo))));

        Assert.Empty(contexto.GetValidationMessages());
    }

    [Fact]
    public void Al_validar_el_formulario_se_quitan_todos()
    {
        var contexto = new EditContext(new NutricionistaNuevoFormulario());
        Renderizar(contexto, ErrorDelCorreo);

        contexto.Validate();

        Assert.Empty(contexto.GetValidationMessages());
    }

    [Fact]
    public void Con_otro_formulario_se_suscribe_al_nuevo_y_deja_el_anterior()
    {
        var anterior = new EditContext(new NutricionistaNuevoFormulario());
        var nuevo = new EditContext(new NutricionistaNuevoFormulario());
        var cut = Renderizar(anterior, ErrorDelCorreo);
        var otrosErrores = new Dictionary<string, string[]> { ["Email"] = ["Otro mensaje."] };

        cut.Render(ps => ps
            .Add(p => p.Value, nuevo)
            .Add(p => p.ChildContent, (RenderFragment)(b => Errores(b, otrosErrores))));

        Assert.Equal(["Otro mensaje."], nuevo.GetValidationMessages());
        nuevo.NotifyFieldChanged(nuevo.Field("Email"));
        Assert.Empty(nuevo.GetValidationMessages());
    }

    private IRenderedComponent<CascadingValue<EditContext>> Renderizar(EditContext contexto, IReadOnlyDictionary<string, string[]>? errores)
        => Render<CascadingValue<EditContext>>(ps => ps
            .Add(p => p.Value, contexto)
            .Add(p => p.ChildContent, (RenderFragment)(b => Errores(b, errores))));

    private static void Errores(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, IReadOnlyDictionary<string, string[]>? errores)
    {
        builder.OpenComponent<ErroresDeLaApi>(0);
        builder.AddComponentParameter(1, nameof(ErroresDeLaApi.Errores), errores);
        builder.CloseComponent();
    }
}
