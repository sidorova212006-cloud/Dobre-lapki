using System.ComponentModel.DataAnnotations;

namespace DobreLapki.Infrastructure.Options;

/// <summary>Настройки серверной аутентификации (секция Auth:Jwt).</summary>
public sealed class AuthOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Auth:Jwt";

    /// <summary>Секретный ключ подписи HS256 (минимум 32 символа).</summary>
    [Required(ErrorMessage = "Ключ Auth:Jwt:Key обязателен.")]
    [MinLength(32, ErrorMessage = "Ключ Auth:Jwt:Key должен содержать не менее 32 символов.")]
    public string Key { get; set; } = string.Empty;

    /// <summary>Издатель токена.</summary>
    [Required]
    public string Issuer { get; set; } = "DobreLapki";

    /// <summary>Аудитория токена.</summary>
    [Required]
    public string Audience { get; set; } = "DobreLapkiClient";

    /// <summary>Время жизни access-токена в часах.</summary>
    [Range(1, 720)]
    public int AccessTokenHours { get; set; } = 2;

    /// <summary>Срок cookie при выборе «Запомнить меня», дней.</summary>
    [Range(1, 365)]
    public int RememberDays { get; set; } = 30;
}
