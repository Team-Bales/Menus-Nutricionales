using System.Globalization;
using Menus.Application.IA;
using Microsoft.Extensions.Options;

namespace Menus.Api.IA;

/// <summary>Registra de forma auditable la aceptación ya validada de términos para un proveedor externo.</summary>
public sealed class RegistroDeTerminosIAHostedService(
    IOptions<IAOptions> opciones,
    ILogger<RegistroDeTerminosIAHostedService> logger) : IHostedService
{
    private readonly IAOptions _opciones = opciones.Value;
    private readonly ILogger<RegistroDeTerminosIAHostedService> _logger = logger;

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (ValidadorDeConfiguracionIA.UsaProveedorExterno(_opciones))
        {
            var terminos = _opciones.Terminos;
            _logger.LogInformation(
                "Términos de IA externa aceptados: Version={Version}, AceptadoPor={AceptadoPor}, Fecha={Fecha}.",
                terminos.Version,
                terminos.AceptadoPor,
                // En ISO: es una constancia, y no debe depender de la cultura del servidor («11/28/2026»). Con un
                // proveedor externo la fecha nunca falta: sin ella la validación de arranque ya detuvo la API.
                terminos.Fecha.GetValueOrDefault().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
