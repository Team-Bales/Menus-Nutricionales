using System;
using System.Threading.Tasks;
using Menus.Api.Auth;
using Menus.Domain;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Abstractions.Security;
using Menus.Domain.Entidades;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Menus.Api.Tests.Configuracion;

/// <summary>Pruebas del servicio de bootstrap del administrador inicial sin base de datos.</summary>
public sealed class AuthBootstrapServiceTests
{
    private (IServiceScopeFactory ScopeFactory, Mock<IUsuarioRepository> Usuarios, Mock<IUnitOfWork> Unidad, Mock<IPasswordHasher> Hasher) Ambiente()
    {
        var usuarios = new Mock<IUsuarioRepository>();
        var unidad = new Mock<IUnitOfWork>();
        var hasher = new Mock<IPasswordHasher>();
        hasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("hash");
        var servicios = new ServiceCollection();
        servicios.AddSingleton(usuarios.Object);
        servicios.AddSingleton(unidad.Object);
        servicios.AddSingleton(hasher.Object);
        return (servicios.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), usuarios, unidad, hasher);
    }

    [Fact]
    public async Task Sin_variables_de_bootstrap_no_crea_nada()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>()).Build();
        var (scopeFactory, usuarios, _, _) = Ambiente();
        usuarios.Setup(u => u.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<Usuario>());
        var logger = Mock.Of<ILogger<AuthBootstrapService>>();

        var servicio = new AuthBootstrapService(scopeFactory, config, logger);

        await servicio.StartAsync(CancellationToken.None);

        usuarios.Verify(u => u.AddAsync(It.IsAny<Usuario>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Con_variables_y_sin_admin_crea_el_administrador_inicial()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AuthBootstrap:Email"] = "admin@ejemplo.com",
            ["AuthBootstrap:Password"] = "Password1234",
        }).Build();
        var (scopeFactory, usuarios, unidad, _) = Ambiente();
        usuarios.Setup(u => u.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<Usuario>());
        usuarios.Setup(u => u.GetByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Usuario?)null);
        var logger = Mock.Of<ILogger<AuthBootstrapService>>();

        var servicio = new AuthBootstrapService(scopeFactory, config, logger);

        await servicio.StartAsync(CancellationToken.None);

        usuarios.Verify(u => u.AddAsync(
            It.Is<Usuario>(a => a.Rol == RolesUsuario.Admin),
            It.IsAny<CancellationToken>()), Times.Once);
        unidad.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Si_ya_existe_un_admin_no_crea_otro()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AuthBootstrap:Email"] = "admin@ejemplo.com",
            ["AuthBootstrap:Password"] = "Password1234",
        }).Build();
        var (scopeFactory, usuarios, _, _) = Ambiente();
        usuarios.Setup(u => u.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Usuario> { Usuario.Crear(Guid.NewGuid(), "admin@ejemplo.com", "hash", RolesUsuario.Admin, null) });
        var logger = Mock.Of<ILogger<AuthBootstrapService>>();

        var servicio = new AuthBootstrapService(scopeFactory, config, logger);

        await servicio.StartAsync(CancellationToken.None);

        usuarios.Verify(u => u.AddAsync(It.IsAny<Usuario>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
