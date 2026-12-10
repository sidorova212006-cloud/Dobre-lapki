using System.Net;
using System.Net.Http.Json;
using DobreLapki.Domain.Common;
using DobreLapki.Domain.Enums;
using DobreLapki.Infrastructure.Seed;
using DobreLapki.Presentation.Contracts.Applications;
using DobreLapki.Presentation.Contracts.Common;

namespace DobreLapki.Tests.Integration;

public sealed class ApplicationsApiTests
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
    public async Task GetAll_Anonymous_ReturnsUnauthorized()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/applications");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_AsUser_ReturnsForbidden()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var response = await user.GetAsync("/api/v1/applications");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_AsModerator_ReturnsSeededApplications()
    {
        using var factory = new TestWebApplicationFactory();
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);

        var response = await moderator.GetAsync("/api/v1/applications?page=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<ApplicationDto>>(TestJson.Options);
        Assert.NotNull(page);
        Assert.Equal(2, page!.TotalCount);
    }

    [Fact]
    public async Task GetAll_WithStatusFilter_ReturnsMatchingApplications()
    {
        using var factory = new TestWebApplicationFactory();
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);

        var response = await moderator.GetAsync("/api/v1/applications?status=approved");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<ApplicationDto>>(TestJson.Options);
        Assert.Single(page!.Items);
        Assert.Equal(ApplicationStatus.Approved, page.Items[0].Status);
    }

    [Fact]
    public async Task Create_Anonymous_ReturnsUnauthorized()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(2, "new-applicant@example.com"), TestJson.Options);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsUser_ReturnsCreatedWithUserId()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var response = await user.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(2, "my-applicant@example.com"), TestJson.Options);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ApplicationDto>(TestJson.Options);
        Assert.NotNull(created);
        Assert.Equal(ApplicationStatus.Pending, created!.Status);
        Assert.Equal(2, created.Animal.Id);
        Assert.Equal(1, created.UserId);
    }

    [Fact]
    public async Task Create_UnknownAnimal_ReturnsNotFound()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var response = await user.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(999, "no-animal@example.com"), TestJson.Options);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("not_found", error!.Code);
    }

    [Fact]
    public async Task Create_InvalidPayload_ReturnsValidationError()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var request = CreateRequest(2, "invalid@example.com");
        request.About = "мало";

        var response = await user.PostAsJsonAsync("/api/v1/applications", request, TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("validation_error", error!.Code);
    }

    [Fact]
    public async Task Create_DuplicatePending_ReturnsConflict()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var request = CreateRequest(2, "duplicate@example.com");
        var first = await user.PostAsJsonAsync("/api/v1/applications", request, TestJson.Options);
        var second = await user.PostAsJsonAsync("/api/v1/applications", request, TestJson.Options);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        var error = await second.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options);
        Assert.Equal("conflict", error!.Code);
    }

    [Fact]
    public async Task My_ReturnsOnlyOwnApplications()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var create = await user.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(2, SeedData.DemoEmail), TestJson.Options);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        var response = await user.GetAsync("/api/v1/applications/my");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<ApplicationDto>>(TestJson.Options);
        Assert.Single(page!.Items);
        Assert.All(page.Items, item => Assert.Equal(1, item.UserId));

        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        var moderatorPage = await moderator.GetAsync("/api/v1/applications/my");
        var moderatorResult = await moderatorPage.Content
            .ReadFromJsonAsync<PagedResult<ApplicationDto>>(TestJson.Options);
        Assert.Equal(0, moderatorResult!.TotalCount);
    }

    [Fact]
    public async Task GetById_Owner_ReturnsOk_OtherUserGetsNotFound_ModeratorGetsOk()
    {
        using var factory = new TestWebApplicationFactory();
        using var owner = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);

        var create = await owner.PostAsJsonAsync(
            "/api/v1/applications", CreateRequest(2, SeedData.DemoEmail), TestJson.Options);
        var created = await create.Content.ReadFromJsonAsync<ApplicationDto>(TestJson.Options);

        var own = await owner.GetAsync($"/api/v1/applications/{created!.Id}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);

        using var other = factory.CreateClient();
        var register = await other.PostAsJsonAsync(
            "/api/v1/users/register",
            new { Name = "Другой", Email = "other@example.com", Password = "secret123" },
            TestJson.Options);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var foreign = await other.GetAsync($"/api/v1/applications/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        var staff = await moderator.GetAsync($"/api/v1/applications/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, staff.StatusCode);
    }

    [Fact]
    public async Task UpdateStatus_UserForbidden_ModeratorOk_InvalidStatusBadRequest()
    {
        using var factory = new TestWebApplicationFactory();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);

        var forbidden = await user.PutAsJsonAsync(
            "/api/v1/applications/2",
            new UpdateApplicationRequest { Status = ApplicationStatus.Approved },
            TestJson.Options);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var approve = await moderator.PutAsJsonAsync(
            "/api/v1/applications/2",
            new UpdateApplicationRequest { Status = ApplicationStatus.Approved },
            TestJson.Options);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);

        // Правка уже принятого решения сотрудником разрешена.
        var reject = await moderator.PutAsJsonAsync(
            "/api/v1/applications/2",
            new UpdateApplicationRequest { Status = ApplicationStatus.Rejected },
            TestJson.Options);
        Assert.Equal(HttpStatusCode.OK, reject.StatusCode);

        var invalid = await moderator.PutAsync(
            "/api/v1/applications/2", JsonContent.Create(new { status = 99 }));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Delete_ModeratorForbidden_AdminNoContent()
    {
        using var factory = new TestWebApplicationFactory();
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        var forbidden = await moderator.DeleteAsync("/api/v1/applications/1");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var response = await admin.DeleteAsync("/api/v1/applications/1");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
