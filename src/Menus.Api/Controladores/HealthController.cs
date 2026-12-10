using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Menus.Api.Controladores;

/// <summary>
/// Endpoint anónimo de salud: devuelve solo <c>Healthy</c>, <c>Degraded</c> o <c>Unhealthy</c>,
/// sin nombres de comprobaciones, versiones, configuración ni mensajes de excepción.
/// </summary>
[ApiController]
[Route("api/health")]
[AllowAnonymous]
public sealed class HealthController : ControllerBase
{
    private readonly HealthCheckService _salud;

    /// <summary>
    /// Crea el controlador con el servicio de comprobaciones de salud registrado.
    /// </summary>
    /// <param name="salud">Servicio de comprobaciones de salud de la API.</param>
    public HealthController(HealthCheckService salud) => _salud = salud;

    /// <summary>Estado de salud del sistema.</summary>
    /// <response code="200">Todo disponible (<c>Healthy</c>) o degradado (<c>Degraded</c>: Mongo o Redis caídos).</response>
    /// <response code="503">PostgreSQL caído o migraciones EF pendientes (<c>Unhealthy</c>).</response>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obtener(CancellationToken ct)
    {
        // Las comprobaciones gestionan su propio tiempo de espera (3 s) con un token propio,
        // nunca cancelado por una desconexión del cliente.
        HealthStatus estado;
        try
        {
            var reporte = await _salud.CheckHealthAsync(CancellationToken.None);
            estado = reporte.Status;
        }
        catch
        {
            // Ninguna excepción debe filtrarse ni producir 500: ante duda, el sistema no está sano.
            estado = HealthStatus.Unhealthy;
        }

        Response.ContentType = "text/plain";
        Response.StatusCode = estado == HealthStatus.Unhealthy
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status200OK;

        var texto = estado.ToString();
        try
        {
            // Se escribe con un token nuevo y distinto del que ya pudiera estar cancelado (ct del cliente).
            using var escritura = CancellationTokenSource.CreateLinkedTokenSource(ct);
            await Response.WriteAsync(texto, escritura.Token);
        }
        catch
        {
            // El cliente ya se desconectó: no hay cuerpo que devolver sin fallar.
        }

        return new EmptyResult();
    }
}
