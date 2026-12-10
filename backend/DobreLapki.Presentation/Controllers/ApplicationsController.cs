using System.Security.Claims;
using DobreLapki.Domain.Common;
using DobreLapki.Domain.Security;
using DobreLapki.Domain.Services;
using DobreLapki.Presentation.Contracts.Applications;
using DobreLapki.Presentation.Contracts.Common;
using DobreLapki.Presentation.Mapping;
using DobreLapki.Presentation.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DobreLapki.Presentation.Controllers;

/// <summary>Заявки на усыновление: создание, свои заявки, модерация.</summary>
[ApiController]
[Route("api/v1/applications")]
[Produces("application/json")]
public sealed class ApplicationsController : ControllerBase
{
    private readonly IApplicationService _service;
    private readonly PaginationOptions _pagination;

    /// <summary>Создаёт контроллер поверх доменного сервиса заявок.</summary>
    public ApplicationsController(
        IApplicationService service, IOptions<PaginationOptions> pagination)
    {
        _service = service;
        _pagination = pagination.Value;
    }

    /// <summary>Возвращает страницу всех заявок (только сотрудники), с фильтром по статусу.</summary>
    [HttpGet]
    [Authorize(Roles = $"{UserRoles.Moderator},{UserRoles.Admin}")]
    [ProducesResponseType(typeof(PagedResult<ApplicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<ApplicationDto>>> GetAll(
        [FromQuery] ApplicationQuery query, CancellationToken cancellationToken)
    {
        var (page, pageSize) = QueryParsing.NormalizePaging(_pagination, query.Page, query.PageSize);
        var result = await _service.GetPagedAsync(
            page, pageSize, query.Status, cancellationToken);

        return Ok(new PagedResult<ApplicationDto>(
            result.Items.Select(application => application.ToDto()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount));
    }

    /// <summary>Возвращает заявки текущего пользователя, сначала новые.</summary>
    [HttpGet("my")]
    [Authorize]
    [ProducesResponseType(typeof(PagedResult<ApplicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<ApplicationDto>>> GetMy(
        [FromQuery] ApplicationQuery query, CancellationToken cancellationToken)
    {
        var (page, pageSize) = QueryParsing.NormalizePaging(_pagination, query.Page, query.PageSize);
        var result = await _service.GetForUserAsync(
            CurrentUserId(), page, pageSize, cancellationToken);

        return Ok(new PagedResult<ApplicationDto>(
            result.Items.Select(application => application.ToDto()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount));
    }

    /// <summary>Возвращает заявку по идентификатору (владелец или сотрудник).</summary>
    [HttpGet("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(ApplicationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApplicationDto>> GetById(
        int id, CancellationToken cancellationToken)
    {
        var application = await _service.GetByIdAsync(
            id, CurrentUserId(), CurrentUserRole(), cancellationToken);
        return Ok(application.ToDto());
    }

    /// <summary>Создаёт заявку на усыновление от имени текущего пользователя.</summary>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(ApplicationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApplicationDto>> Create(
        [FromBody] CreateApplicationRequest request, CancellationToken cancellationToken)
    {
        var application = await _service.CreateAsync(
            request.ToDraft(), CurrentUserId(), cancellationToken);
        var dto = application.ToDto();
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    /// <summary>Изменяет статус заявки (только сотрудники).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{UserRoles.Moderator},{UserRoles.Admin}")]
    [ProducesResponseType(typeof(ApplicationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApplicationDto>> Update(
        int id, [FromBody] UpdateApplicationRequest request, CancellationToken cancellationToken)
    {
        var application = await _service.UpdateAsync(
            id, new Domain.Models.ApplicationUpdateDraft(request.Status),
            CurrentUserRole(), cancellationToken);
        return Ok(application.ToDto());
    }

    /// <summary>Удаляет заявку (только администратор).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    private int CurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id)
            ? id
            : throw new UnauthorizedException("Не авторизован.");
    }

    private string CurrentUserRole() =>
        User.FindFirstValue(ClaimTypes.Role) ?? UserRoles.User;
}
