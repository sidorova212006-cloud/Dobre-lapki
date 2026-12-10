using DobreLapki.Domain.Entities;

namespace DobreLapki.Domain.Security;

/// <summary>Создание подписанных access-токенов.</summary>
public interface ITokenService
{
    /// <summary>Создаёт JWT для пользователя. Роль попадает в токен claim'ом.</summary>
    string CreateToken(User user);
}
