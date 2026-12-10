using DobreLapki.Domain.Common;
using DobreLapki.Domain.Entities;

namespace DobreLapki.Domain.Services;

/// <summary>Административное управление пользователями.</summary>
public interface IUserAdminService
{
    /// <summary>Постраничный список пользователей с поиском по имени и email.</summary>
    Task<PagedResult<User>> GetUsersAsync(
        int page, int pageSize, string? search, CancellationToken cancellationToken);

    /// <summary>Блокирует пользователя.</summary>
    Task<User> BlockAsync(int actorId, int userId, CancellationToken cancellationToken);

    /// <summary>Разблокирует пользователя.</summary>
    Task<User> UnblockAsync(int actorId, int userId, CancellationToken cancellationToken);
}
