using System.Net;
using System.Net.Http.Json;
using DobreLapki.Domain.Common;
using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Enums;
using DobreLapki.Domain.Repositories;
using DobreLapki.Infrastructure.Seed;
using DobreLapki.Presentation.Contracts.Common;
using DobreLapki.Presentation.Contracts.Users;
using Microsoft.Extensions.DependencyInjection;

namespace DobreLapki.Tests.Integration;

public sealed class AdminUsersApiTests
{
    [Fact]
    public async Task GetAll_AnonymousUnauthorized_UserAndModeratorForbidden_AdminOk()
    {
        using var factory = new TestWebApplicationFactory();
        using var anonymous = factory.CreateClient();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/v1/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await moderator.GetAsync("/api/v1/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/admin/users")).StatusCode);
    }

    [Fact]
    public async Task GetAll_PaginatesSortsAndSearches()
    {
        using var factory = new TestWebApplicationFactory();
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var response = await admin.GetAsync("/api/v1/admin/users?page=1&pageSize=2");
        var page = await response.Content.ReadFromJsonAsync<PagedResult<AdminUserDto>>(TestJson.Options);

        Assert.Equal(1, page!.Page);
        Assert.Equal(2, page.PageSize);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        // created_at DESC: администратор (id 3) создан позже всех.
        Assert.Equal(3, page.Items[0].Id);

        var byEmail = await admin.GetAsync("/api/v1/admin/users?search=MODERATOR");
        var emailPage = await byEmail.Content.ReadFromJsonAsync<PagedResult<AdminUserDto>>(TestJson.Options);
        var only = Assert.Single(emailPage!.Items);
        Assert.Equal(SeedData.ModeratorEmail, only.Email);

        var byName = await admin.GetAsync("/api/v1/admin/users?search=анн");
        var namePage = await byName.Content.ReadFromJsonAsync<PagedResult<AdminUserDto>>(TestJson.Options);
        Assert.Contains(namePage!.Items, item => item.Id == 1);
    }

    [Fact]
    public async Task GetAll_DoesNotExposePasswordSecrets()
    {
        using var factory = new TestWebApplicationFactory();
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var response = await admin.GetAsync("/api/v1/admin/users");
        var raw = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("passwordHash", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordSalt", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BlockAndUnblock_ChangeState()
    {
        using var factory = new TestWebApplicationFactory();
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var block = await admin.PutAsync("/api/v1/admin/users/1/block", null);
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);
        var blocked = await block.Content.ReadFromJsonAsync<AdminUserDto>(TestJson.Options);
        Assert.True(blocked!.IsBlocked);

        var unblock = await admin.PutAsync("/api/v1/admin/users/1/unblock", null);
        Assert.Equal(HttpStatusCode.OK, unblock.StatusCode);
        var unblocked = await unblock.Content.ReadFromJsonAsync<AdminUserDto>(TestJson.Options);
        Assert.False(unblocked!.IsBlocked);

        using var client = factory.CreateClient();
        var login = await IntegrationAuth.LoginAsync(
            client, SeedData.DemoEmail, SeedData.DemoPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Block_SelfAndAdmin_ReturnsConflict_UnknownReturnsNotFound()
    {
        using var factory = new TestWebApplicationFactory();
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var self = await admin.PutAsync("/api/v1/admin/users/3/block", null);
        Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);

        var otherAdmin = await CreateSecondAdminAsync(factory, "admin2@example.com");
        var blockOtherAdmin = await admin.PutAsync($"/api/v1/admin/users/{otherAdmin}/block", null);
        Assert.Equal(HttpStatusCode.Conflict, blockOtherAdmin.StatusCode);

        var unknown = await admin.PutAsync("/api/v1/admin/users/999/block", null);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task DeleteUser_NonAdminForbidden_AdminSelfAndAdminConflict_SuccessRemoves()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync("/api/v1/users/2")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await moderator.DeleteAsync("/api/v1/users/2")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync("/api/v1/users/3")).StatusCode);

        var otherAdmin = await CreateSecondAdminAsync(factory, "admin2@example.com");
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await admin.DeleteAsync($"/api/v1/users/{otherAdmin}")).StatusCode);

        var deleted = await admin.DeleteAsync("/api/v1/users/1");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var client = factory.CreateClient();
        var login = await IntegrationAuth.LoginAsync(
            client, SeedData.DemoEmail, SeedData.DemoPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    private static async Task<int> CreateSecondAdminAsync(
        TestWebApplicationFactory factory, string email)
    {
        using var client = factory.CreateClient();
        var register = await client.PostAsJsonAsync(
            "/api/v1/users/register",
            new { Name = "Второй админ", Email = email, Password = "secret123" },
            TestJson.Options);
        var created = await register.Content.ReadFromJsonAsync<UserDto>(TestJson.Options);

        var repository = factory.Services.GetRequiredService<IUserRepository>();
        var stored = await repository.GetByIdAsync(created!.Id, default);
        stored!.Role = UserRole.Admin;
        await repository.UpdateAsync(stored, default);

        return created.Id;
    }
}
