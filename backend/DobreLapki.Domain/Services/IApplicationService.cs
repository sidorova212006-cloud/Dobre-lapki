using DobreLapki.Domain.Common;
using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Enums;
using DobreLapki.Domain.Models;

namespace DobreLapki.Domain.Services;

/// <summary>Доменный сервис заявок на усыновление.</summary>
public interface IApplicationService
{
    /// <summary>Возвращает страницу всех заявок (для сотрудников), с фильтром по статусу.</summary>
    Task<PagedResult<AdoptionApplication>> GetPagedAsync(
        int page, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken);

    /// <summary>Возвращает страницу заявок конкретного пользователя.</summary>
    Task<PagedResult<AdoptionApplication>> GetForUserAsync(
        int userId, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает заявку по идентификатору. Владелец или сотрудник; иначе 404
    /// (не раскрываем существование чужой заявки).
    /// </summary>
    Task<AdoptionApplication> GetByIdAsync(
        int id, int actorId, string actorRole, CancellationToken cancellationToken);

    /// <summary>Создаёт заявку после проверки доменных правил, привязывая её к пользователю.</summary>
    Task<AdoptionApplication> CreateAsync(
        ApplicationDraft draft, int userId, CancellationToken cancellationToken);

    /// <summary>Изменяет статус заявки (только сотрудники).</summary>
    Task<AdoptionApplication> UpdateAsync(
        int id, ApplicationUpdateDraft draft, string actorRole, CancellationToken cancellationToken);

    /// <summary>Удаляет заявку или бросает NotFoundException.</summary>
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
