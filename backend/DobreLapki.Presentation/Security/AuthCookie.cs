using DobreLapki.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace DobreLapki.Presentation.Security;

/// <summary>Запись и удаление httpOnly-cookie access_token.</summary>
public sealed class AuthCookie
{
    /// <summary>Имя cookie с access-токеном.</summary>
    public const string Name = "access_token";

    private readonly AuthOptions _options;
    private readonly IWebHostEnvironment _environment;

    /// <summary>Создаёт писатель cookie поверх настроек аутентификации.</summary>
    public AuthCookie(IOptions<AuthOptions> options, IWebHostEnvironment environment)
    {
        _options = options.Value;
        _environment = environment;
    }

    private bool SecureCookie =>
        !_environment.IsDevelopment() && !_environment.IsEnvironment("Testing");

    /// <summary>Пишет токен в httpOnly-cookie. При «запомнить меня» cookie долгоживущая.</summary>
    public void Write(HttpResponse response, string token, bool remember)
    {
        var options = new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = SecureCookie,
            Path = "/"
        };

        if (remember)
        {
            options.MaxAge = TimeSpan.FromDays(_options.RememberDays);
        }

        response.Cookies.Append(Name, token, options);
    }

    /// <summary>Удаляет cookie с токеном.</summary>
    public void Delete(HttpResponse response)
    {
        response.Cookies.Delete(Name, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = SecureCookie,
            Path = "/"
        });
    }
}
