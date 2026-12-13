using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Menus.Domain;
using Menus.Domain.Abstractions.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Menus.Infrastructure.Security;

/// <summary>
/// Implementación de <see cref="ITokenEmitter"/> que genera tokens JWT firmados con HS256.
/// </summary>
public sealed class JwtTokenService : ITokenEmitter
{
    private readonly JwtOptions _options;
    private readonly SigningCredentials _credentials;

    /// <param name="options">Configuración del token.</param>
    /// <exception cref="ArgumentNullException">Si <paramref name="options"/> es nulo.</exception>
    /// <exception cref="InvalidOperationException">
    /// Si la clave o el emisor están vacíos, la clave es demasiado corta o la vigencia no es positiva.
    /// </exception>
    public JwtTokenService(IOptions<JwtOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options.Value;
        JwtBearerConfiguration.Validate(_options);
        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key)),
            SecurityAlgorithms.HmacSha256);
    }

    /// <inheritdoc/>
    public TokenEmitido Emitir(
        Guid usuarioId,
        string rol,
        Guid? entidadId = null,
        string? especialidad = null,
        bool esJefeNutricion = false)
    {
        if (!RolesUsuario.EsValido(rol))
        {
            throw new ArgumentException($"El rol '{rol}' no es válido.", nameof(rol));
        }

        if (esJefeNutricion && rol != RolesUsuario.Nutricionista)
        {
            throw new ArgumentException(
                "Solo un nutricionista puede ser jefe de nutrición.",
                nameof(esJefeNutricion));
        }

        var claims = new List<Claim>
        {
            new(JwtClaimTypes.Subject, usuarioId.ToString()),
            new(JwtClaimTypes.Role, rol),
        };

        if (entidadId.HasValue)
        {
            claims.Add(new Claim(JwtClaimTypes.EntidadId, entidadId.Value.ToString()));
        }

        if (!string.IsNullOrWhiteSpace(especialidad))
        {
            claims.Add(new Claim(JwtClaimTypes.Especialidad, especialidad));
        }

        if (esJefeNutricion)
        {
            claims.Add(new Claim(JwtClaimTypes.JefeNutricion, bool.TrueString));
        }

        var ahora = DateTime.UtcNow;
        var expira = ahora.AddMinutes(_options.ExpiresMinutes);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: ahora,
            expires: expira,
            signingCredentials: _credentials);

        var tokenSerializado = new JwtSecurityTokenHandler().WriteToken(token);
        return new TokenEmitido(tokenSerializado, expira);
    }
}
