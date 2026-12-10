using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Security;
using DobreLapki.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DobreLapki.Infrastructure.Security;

/// <summary>Создание JWT (HS256) с ролью в claim'ах.</summary>
public sealed class JwtTokenService : ITokenService
{
    private readonly AuthOptions _options;

    // Не преобразуем длинные URI-имена claim'ов в короткие: иначе ClaimTypes.Role
    // и ClaimTypes.NameIdentifier не совпадут с настройками валидации.
    private static readonly JwtSecurityTokenHandler Handler = CreateHandler();

    /// <summary>Создаёт сервис поверх настроек аутентификации.</summary>
    public JwtTokenService(IOptions<AuthOptions> options)
    {
        _options = options.Value;
    }

    /// <inheritdoc />
    public string CreateToken(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, UserRoles.FromRole(user.Role)),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(_options.AccessTokenHours),
            signingCredentials: credentials);

        return Handler.WriteToken(token);
    }

    private static JwtSecurityTokenHandler CreateHandler()
    {
        var handler = new JwtSecurityTokenHandler();
        handler.OutboundClaimTypeMap.Clear();
        return handler;
    }
}
