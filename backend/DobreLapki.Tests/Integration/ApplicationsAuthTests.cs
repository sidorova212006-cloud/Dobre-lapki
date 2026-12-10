using System.Net;
using System.Net.Http.Json;
using DobreLapki.Domain.Enums;
using DobreLapki.Infrastructure.Seed;
using DobreLapki.Presentation.Contracts.Applications;

namespace DobreLapki.Tests.Integration;

/// <summary>Матрица прав на заявки: гость, user, moderator, admin.</summary>
public sealed class ApplicationsAuthTests
{
    private static CreateApplicationRequest CreateRequest(int animalId, string email) => new()
    {
        AnimalId = animalId,
        FullName = "Иван Петров",
        Email = email,
        Phone = "+7 900 111-22-33",
        About = "Люблю животных, есть опыт содержания собак и кошек."
    };

    [Fact]
    public async Task StaffOnlyEndpoints_EnforceRoles()
    {
        using var factory = new TestWebApplicationFactory();
        using var anonymous = factory.CreateClient();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/applications")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/v1/applications")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await moderator.GetAsync("/api/v1/applications")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/applications")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(2, "anon@example.com"), TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await user.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(2, "user@example.com"), TestJson.Options)).StatusCode);
    }

    [Fact]
    public async Task MyAndById_RespectOwnership()
    {
        using var factory = new TestWebApplicationFactory();
        using var owner = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var create = await owner.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(2, SeedData.DemoEmail), TestJson.Options);
        var created = await create.Content.ReadFromJsonAsync<ApplicationDto>(TestJson.Options);

        var my = await owner.GetAsync("/api/v1/applications/my");
        Assert.Equal(HttpStatusCode.OK, my.StatusCode);

        using var other = factory.CreateClient();
        await other.PostAsJsonAsync(
            "/api/v1/users/register",
            new { Name = "Другой", Email = "other@example.com", Password = "secret123" },
            TestJson.Options);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await other.GetAsync($"/api/v1/applications/{created!.Id}")).StatusCode);

        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        Assert.Equal(
            HttpStatusCode.OK,
            (await moderator.GetAsync($"/api/v1/applications/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task StatusChangeAndDelete_EnforceRoles()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await user.PutAsJsonAsync(
            "/api/v1/applications/2",
            new UpdateApplicationRequest { Status = ApplicationStatus.Approved },
            TestJson.Options)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await moderator.PutAsJsonAsync(
            "/api/v1/applications/2",
            new UpdateApplicationRequest { Status = ApplicationStatus.Approved },
            TestJson.Options)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.PutAsync(
            "/api/v1/applications/2",
            JsonContent.Create(new { status = 99 }))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await moderator.DeleteAsync("/api/v1/applications/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync("/api/v1/applications/1")).StatusCode);
    }
}
