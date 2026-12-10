namespace DobreLapki.Domain.Enums;

/// <summary>Роль пользователя в системе.</summary>
public enum UserRole
{
    /// <summary>Обычный пользователь.</summary>
    User = 0,

    /// <summary>Модератор: заявки и CRUD животных.</summary>
    Moderator = 1,

    /// <summary>Администратор: полный доступ, управление пользователями.</summary>
    Admin = 2
}
