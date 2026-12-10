using DobreLapki.Domain.Enums;

namespace DobreLapki.Domain.Security;

/// <summary>
/// Строковые имена ролей. Значения совпадают с колонкой users.role, claim'ом JWT
/// и строками атрибутов [Authorize(Roles = ...)].
/// </summary>
public static class UserRoles
{
    /// <summary>Обычный пользователь.</summary>
    public const string User = "user";

    /// <summary>Модератор.</summary>
    public const string Moderator = "moderator";

    /// <summary>Администратор.</summary>
    public const string Admin = "admin";

    /// <summary>Преобразует роль в строку для БД и JWT.</summary>
    public static string FromRole(UserRole role) => role switch
    {
        UserRole.Moderator => Moderator,
        UserRole.Admin => Admin,
        _ => User
    };

    /// <summary>Разбирает строку роли; неизвестное значение считается обычным пользователем.</summary>
    public static UserRole ToRole(string? role) => role?.Trim().ToLowerInvariant() switch
    {
        Moderator => UserRole.Moderator,
        Admin => UserRole.Admin,
        _ => UserRole.User
    };

    /// <summary>Проверяет, относится ли роль к сотрудникам (модератор или администратор).</summary>
    public static bool IsStaff(string? role) =>
        ToRole(role) is UserRole.Moderator or UserRole.Admin;
}
