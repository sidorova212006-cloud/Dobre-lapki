using DobreLapki.Domain.Common;
using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Enums;
using DobreLapki.Domain.Repositories;
using DobreLapki.Domain.Validation;

namespace DobreLapki.Domain.Services;

/// <summary>Реализация административного управления пользователями.</summary>
public sealed class UserAdminService : IUserAdminService
{
    private readonly IUserRepository _repository;

    /// <summary>Создаёт сервис поверх репозитория пользователей.</summary>
    public UserAdminService(IUserRepository repository)
    {
        _repository = repository;
    }

    /// <inheritdoc />
    public Task<PagedResult<User>> GetUsersAsync(
        int page, int pageSize, string? search, CancellationToken cancellationToken)
    {
        PaginationGuard.Validate(page, pageSize);
        return _repository.GetPagedAsync(page, pageSize, search, cancellationToken);
    }

    /// <inheritdoc />
    public Task<User> BlockAsync(int actorId, int userId, CancellationToken cancellationToken) =>
        SetBlockedAsync(actorId, userId, true, cancellationToken);

    /// <inheritdoc />
    public Task<User> UnblockAsync(int actorId, int userId, CancellationToken cancellationToken) =>
        SetBlockedAsync(actorId, userId, false, cancellationToken);

    private async Task<User> SetBlockedAsync(
        int actorId, int userId, bool blocked, CancellationToken cancellationToken)
    {
        if (userId <= 0)
        {
            throw new DomainValidationException("Идентификатор пользователя должен быть положительным.");
        }

        var target = await _repository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException($"Пользователь с идентификатором {userId} не найден.");

        if (target.Id == actorId)
        {
            throw new ConflictException("Нельзя изменить блокировку собственного аккаунта.");
        }

        if (target.Role == UserRole.Admin)
        {
            throw new ConflictException("Нельзя изменить блокировку администратора.");
        }

        target.IsBlocked = blocked;

        return await _repository.UpdateAsync(target, cancellationToken)
            ?? throw new NotFoundException($"Пользователь с идентификатором {userId} не найден.");
    }
}
