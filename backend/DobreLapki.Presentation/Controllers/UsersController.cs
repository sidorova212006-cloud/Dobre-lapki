using System.Security.Claims;
using DobreLapki.Domain.Common;
using DobreLapki.Domain.Security;
using DobreLapki.Domain.Services;
using DobreLapki.Presentation.Contracts.Common;
using DobreLapki.Presentation.Contracts.Users;
using DobreLapki.Presentation.Mapping;
using DobreLapki.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DobreLapki.Presentation.Controllers;

/// <summary>Пользователи: регистрация, вход, профиль и CRUD.</summary>
[ApiController]
[Route("api/v1/users")]
[Produces("application/json")]
public sealed class UsersController : ControllerBase
{
    private readonly IUserService _service;
    private readonly ITokenService _tokens;
    private readonly AuthCookie _cookie;

    /// <summary>Создаёт контроллер поверх доменного сервиса пользователей.</summary>
    public UsersController(IUserService service, ITokenService tokens, AuthCookie cookie)
    {
        _service = service;
        _tokens = tokens;
        _cookie = cookie;
    }

    /// <summary>Возвращает текущего пользователя по id из токена.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserDto>> Me(CancellationToken cancellationToken)
    {
        var user = await _service.GetByIdAsync(CurrentUserId(), cancellationToken);
        return Ok(user.ToDto());
    }

    /// <summary>Возвращает пользователя по идентификатору.</summary>
    [HttpGet("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var actorId = CurrentUserId();
        var actorRole = CurrentUserRole();

        if (id != actorId && !UserRoles.IsStaff(actorRole))
        {
            throw new ForbiddenException("Доступ запрещён.");
        }

        var user = await _service.GetByIdAsync(id, cancellationToken);
        return Ok(user.ToDto());
    }

    /// <summary>Регистрирует нового пользователя и сразу выполняет вход.</summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Register(
        [FromBody] RegisterUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _service.RegisterAsync(request.ToDraft(), cancellationToken);
        _cookie.Write(Response, _tokens.CreateToken(user), remember: true);

        var dto = user.ToDto();
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    /// <summary>Проверяет учётные данные и устанавливает cookie с JWT.</summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<UserDto>> Login(
        [FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await _service.LoginAsync(request.ToDraft(), cancellationToken);
        _cookie.Write(Response, _tokens.CreateToken(user), request.Remember);
        return Ok(user.ToDto());
    }

    /// <summary>Удаляет cookie с токеном.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Logout()
    {
        _cookie.Delete(Response);
        return NoContent();
    }

    /// <summary>Полностью обновляет профиль пользователя.</summary>
    [HttpPut("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Update(
        int id, [FromBody] UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _service.UpdateAsync(
            id, request.ToDraft(), CurrentUserId(), CurrentUserRole(), cancellationToken);
        return Ok(user.ToDto());
    }

    /// <summary>Удаляет пользователя (только администратор).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id, CurrentUserId(), CurrentUserRole(), cancellationToken);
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
