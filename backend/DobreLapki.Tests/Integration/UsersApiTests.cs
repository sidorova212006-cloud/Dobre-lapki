using System.Net;
using System.Net.Http.Json;
using DobreLapki.Infrastructure.Seed;
using DobreLapki.Presentation.Contracts.Common;
using DobreLapki.Presentation.Contracts.Users;

namespace DobreLapki.Tests.Integration;

public sealed class UsersApiTests
{
    [Fact]
    public async Task Register_ReturnsCreatedWithUserRoleAndCookie()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/users/register",
            new
            {
                Name = "Иван",
                Email = "ivan@example.com",
                Phone = "+7 900 111-22-33",
                Password = "secret123",
                Role = "admin"
            },
            TestJson.Options);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("access_token=", cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);

        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", raw, StringComparison.OrdinalIgnoreCase);

        var created = await response.Content.ReadFromJsonAsync<UserDto>(TestJson.Options);
        Assert.NotNull(created);
        Assert.Equal("ivan@example.com", created!.Email);
        // Роль через API не выдаётся — даже при попытке передать admin.
        Assert.Equal("user", created.Role);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var request = new RegisterUserRequest
        {
            Name = "Иван",
            Email = "duplicate@example.com",
            Password = "secret123"
        };

        var first = await client.PostAsJsonAsync("/api/v1/users/register", request, TestJson.Options);
        var second = await client.PostAsJsonAsync("/api/v1/users/register", request, TestJson.Options);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Register_ShortPassword_ReturnsValidationError()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/users/register",
            new RegisterUserRequest
            {
                Name = "Иван",
                Email = "short@example.com",
                Password = "123"
            },
            TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("validation_error", error!.Code);
    }

    [Fact]
    public async Task Login_WithDemoCredentials_ReturnsUserAndCookie()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await IntegrationAuth.LoginAsync(
            client, SeedData.DemoEmail, SeedData.DemoPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("access_token=", cookie);

        var user = await response.Content.ReadFromJsonAsync<UserDto>(TestJson.Options);
        Assert.NotNull(user);
        Assert.Equal(SeedData.DemoEmail, user!.Email);
        Assert.Equal("user", user.Role);
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_ReturnSameUnauthorized()
    {
        using var factory = new TestWebApplicationFactory();
        using var wrongClient = factory.CreateClient();
        using var unknownClient = factory.CreateClient();

        var wrong = await IntegrationAuth.LoginAsync(wrongClient, SeedData.DemoEmail, "wrong-password");
        var unknown = await IntegrationAuth.LoginAsync(
            unknownClient, "unknown@example.com", "secret123");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);

        var wrongError = await wrong.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        var unknownError = await unknown.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("unauthorized", wrongError!.Code);
        Assert.Equal(wrongError.Message, unknownError!.Message);
    }

    [Fact]
    public async Task Login_BlockedAccount_ReturnsForbiddenAccountBlocked()
    {
        using var factory = new TestWebApplicationFactory();
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);
        var block = await admin.PutAsync("/api/v1/admin/users/1/block", null);
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        using var client = factory.CreateClient();
        var response = await IntegrationAuth.LoginAsync(
            client, SeedData.DemoEmail, SeedData.DemoPassword);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("account_blocked", error!.Code);
        Assert.Equal("Аккаунт заблокирован.", error.Message);
    }

    [Fact]
    public async Task Me_Anonymous_ReturnsUnauthorized()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("unauthorized", error!.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.TraceId));
    }

    [Fact]
    public async Task Me_AfterLogin_ReturnsCurrentUser_AndAfterLogout_ReturnsUnauthorized()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var me = await client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.Content.ReadFromJsonAsync<UserDto>(TestJson.Options);
        Assert.Equal(SeedData.DemoEmail, user!.Email);

        var logout = await client.PostAsync("/api/v1/users/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var afterLogout = await client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Fact]
    public async Task BlockedUser_WithLiveCookie_GetsUnauthorized()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var block = await admin.PutAsync("/api/v1/admin/users/1/block", null);
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        var me = await user.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task ForbiddenRole_ReturnsForbiddenInUnifiedFormat()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var response = await user.GetAsync("/api/v1/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("forbidden", error!.Code);
    }

    [Fact]
    public async Task GetById_Unknown_ReturnsNotFound()
    {
        using var factory = new TestWebApplicationFactory();
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var response = await admin.GetAsync("/api/v1/users/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetById_OtherUserProfile_ForbiddenForUser()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var response = await user.GetAsync("/api/v1/users/2");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Update_Self_ReturnsUpdatedProfile()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var response = await client.PutAsJsonAsync(
            "/api/v1/users/1",
            new UpdateUserRequest
            {
                Name = "Анна Смирнова",
                Email = SeedData.DemoEmail,
                Phone = "+7 900 123-45-67"
            },
            TestJson.Options);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<UserDto>(TestJson.Options);
        Assert.Equal("Анна Смирнова", updated!.Name);
        Assert.Equal("+7 900 123-45-67", updated.Phone);
    }

    [Fact]
    public async Task Update_OtherUser_ForbiddenForModerator()
    {
        using var factory = new TestWebApplicationFactory();
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);

        var response = await moderator.PutAsJsonAsync(
            "/api/v1/users/1",
            new UpdateUserRequest { Name = "Чужой профиль", Email = SeedData.DemoEmail },
            TestJson.Options);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Update_Unknown_ReturnsNotFound()
    {
        using var factory = new TestWebApplicationFactory();
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var response = await admin.PutAsJsonAsync(
            "/api/v1/users/999",
            new UpdateUserRequest { Name = "Никто", Email = "nobody@example.com" },
            TestJson.Options);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
