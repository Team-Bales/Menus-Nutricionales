using FluentValidation.TestHelper;
using Menus.Application.GestionDeMenus.ConfeccionarMenuManual;
using Xunit;

namespace Menus.Application.Tests.GestionDeMenus;

/// <summary>Pruebas de forma del validador de confección manual (#393): errores de forma responden 422.</summary>
public sealed class ConfeccionarMenuManualValidatorTests
{
    private readonly ConfeccionarMenuManualValidator _validador = new();

    [Fact]
    public void Un_comando_valido_no_tiene_errores()
    {
        var comando = new ConfeccionarMenuManualCommand(
            Guid.NewGuid(), [Guid.NewGuid(), Guid.NewGuid()], null);
        var resultado = _validador.TestValidate(comando);
        Assert.True(resultado.IsValid);
    }

    [Fact]
    public void Exige_una_dieta()
    {
        var comando = new ConfeccionarMenuManualCommand(Guid.Empty, [Guid.NewGuid()], null);
        _validador.TestValidate(comando).ShouldHaveValidationErrorFor(c => c.DietaId);
    }

    [Fact]
    public void Exige_al_menos_un_item()
    {
        var comando = new ConfeccionarMenuManualCommand(Guid.NewGuid(), [], null);
        _validador.TestValidate(comando).ShouldHaveValidationErrorFor(c => c.ItemIds);
    }

    [Fact]
    public void No_admite_un_item_vacio_GuidEmpty()
    {
        var comando = new ConfeccionarMenuManualCommand(Guid.NewGuid(), [Guid.Empty, Guid.NewGuid()], null);
        _validador.TestValidate(comando).ShouldHaveValidationErrorFor(c => c.ItemIds);
    }

    [Fact]
    public void No_admite_items_duplicados()
    {
        var repetido = Guid.NewGuid();
        var comando = new ConfeccionarMenuManualCommand(Guid.NewGuid(), [repetido, repetido], null);
        _validador.TestValidate(comando).ShouldHaveValidationErrorFor(c => c.ItemIds);
    }

    [Fact]
    public void El_menu_rechazado_proporcionado_no_puede_ser_vacio()
    {
        var comando = new ConfeccionarMenuManualCommand(Guid.NewGuid(), [Guid.NewGuid()], Guid.Empty);
        _validador.TestValidate(comando).ShouldHaveValidationErrorFor(c => c.MenuRechazadoId);
    }

    [Fact]
    public void El_menu_rechazado_es_opcional()
    {
        var comando = new ConfeccionarMenuManualCommand(Guid.NewGuid(), [Guid.NewGuid()], null);
        var resultado = _validador.TestValidate(comando);
        Assert.True(resultado.IsValid);
    }
}
