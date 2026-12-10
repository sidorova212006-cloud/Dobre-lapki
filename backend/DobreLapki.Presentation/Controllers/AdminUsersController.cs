using System.Security.Claims;
using DobreLapki.Domain.Common;
using DobreLapki.Domain.Security;
using DobreLapki.Domain.Services;
using DobreLapki.Presentation.Contracts.Common;
using DobreLapki.Presentation.Contracts.Users;
using DobreLapki.Presentation.Mapping;
using DobreLapki.Presentation.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DobreLapki.Presentation.Controllers;

/// <summary>Администрирование пользователей: список, блокировка, разблокировка.</summary>
[ApiController]
[Route("api/v1/admin/users")]
[Authorize(Roles = UserRoles.Admin)]
[Produces("application/json")]
public sealed class AdminUsersController : ControllerBase
{
    private readonly IUserAdminService _service;
    private readonly PaginationOptions _pagination;

    /// <summary>Создаёт контроллер поверх административного сервиса пользователей.</summary>
    public AdminUsersController(
        IUserAdminService service, IOptions<PaginationOptions> pagination)
    {
        _service = service;
        _pagination = pagination.Value;
    }

    /// <summary>Возвращает страницу пользователей с поиском.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AdminUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> GetAll(
        [FromQuery] AdminUserQuery query, CancellationToken cancellationToken)
    {
        var (page, pageSize) = QueryParsing.NormalizePaging(
            _pagination, query.Page, query.PageSize);
        var result = await _service.GetUsersAsync(
            page, pageSize, query.Search, cancellationToken);

        return Ok(new PagedResult<AdminUserDto>(
            result.Items.Select(user => user.ToAdminDto()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount));
    }

    /// <summary>Блокирует пользователя.</summary>
    [HttpPut("{id:int}/block")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> Block(
        int id, CancellationToken cancellationToken)
    {
        var user = await _service.BlockAsync(CurrentUserId(), id, cancellationToken);
        return Ok(user.ToAdminDto());
    }

    /// <summary>Разблокирует пользователя.</summary>
    [HttpPut("{id:int}/unblock")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> Unblock(
        int id, CancellationToken cancellationToken)
    {
        var user = await _service.UnblockAsync(CurrentUserId(), id, cancellationToken);
        return Ok(user.ToAdminDto());
    }

    private int CurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id)
            ? id
            : throw new UnauthorizedException("Не авторизован.");
    }
}
