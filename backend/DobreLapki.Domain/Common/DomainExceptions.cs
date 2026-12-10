namespace DobreLapki.Domain.Common;

/// <summary>Базовое исключение домена.</summary>
public class DomainException : Exception
{
    /// <summary>Создаёт доменное исключение с сообщением для клиента.</summary>
    public DomainException(string message) : base(message)
    {
    }
}

/// <summary>Ошибка валидации входных данных (HTTP 400).</summary>
public sealed class DomainValidationException : DomainException
{
    /// <summary>Создаёт ошибку валидации.</summary>
    public DomainValidationException(string message) : base(message)
    {
    }
}

/// <summary>Запрошенный объект не найден (HTTP 404).</summary>
public sealed class NotFoundException : DomainException
{
    /// <summary>Создаёт ошибку «не найдено».</summary>
    public NotFoundException(string message) : base(message)
    {
    }
}

/// <summary>Конфликт состояния или дубликат (HTTP 409).</summary>
public sealed class ConflictException : DomainException
{
    /// <summary>Создаёт ошибку конфликта.</summary>
    public ConflictException(string message) : base(message)
    {
    }
}

/// <summary>Не аутентифицирован (HTTP 401).</summary>
public sealed class UnauthorizedException : DomainException
{
    /// <summary>Создаёт ошибку «не авторизован».</summary>
    public UnauthorizedException(string message) : base(message)
    {
    }
}

/// <summary>Недостаточно прав (HTTP 403).</summary>
public sealed class ForbiddenException : DomainException
{
    /// <summary>Создаёт ошибку «доступ запрещён».</summary>
    public ForbiddenException(string message) : base(message)
    {
    }
}

/// <summary>Вход в заблокированный аккаунт (HTTP 403).</summary>
public sealed class AccountBlockedException : DomainException
{
    /// <summary>Создаёт ошибку «аккаунт заблокирован».</summary>
    public AccountBlockedException(string message) : base(message)
    {
    }
}
