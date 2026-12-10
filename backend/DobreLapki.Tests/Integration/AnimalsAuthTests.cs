using System.Net;
using System.Net.Http.Json;
using DobreLapki.Domain.Enums;
using DobreLapki.Infrastructure.Seed;
using DobreLapki.Presentation.Contracts.Animals;

namespace DobreLapki.Tests.Integration;

/// <summary>Матрица прав на CRUD животных.</summary>
public sealed class AnimalsAuthTests
{
    private static CreateAnimalRequest CreateRequest(string name) => new()
    {
        Name = name,
        Type = AnimalType.Dog,
        Gender = AnimalGender.Male,
        AgeYears = 3,
        Breed = "Метис",
        Description = "Активный и добрый пёс, который ищет новый дом и заботливых хозяев.",
        Photos = new List<string> { "https://example.com/dog.jpg" },
        Health = "в норме",
        Sterilized = true,
        Vaccinated = true,
        ArrivedAt = new DateOnly(2026, 2, 1)
    };

    [Fact]
    public async Task GetMethods_ArePublic()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/animals")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/animals/popular")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/animals/1")).StatusCode);
    }

    [Fact]
    public async Task Mutations_EnforceRoles()
    {
        using var factory = new TestWebApplicationFactory();
        using var anonymous = factory.CreateClient();
        using var user = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.DemoEmail, SeedData.DemoPassword);
        using var moderator = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.ModeratorEmail, SeedData.ModeratorPassword);
        using var admin = await IntegrationAuth.LoginAsAsync(
            factory, SeedData.AdminEmail, SeedData.AdminPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(
            "/api/v1/animals", CreateRequest("Аноним"), TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync(
            "/api/v1/animals", CreateRequest("Пользователь"), TestJson.Options)).StatusCode);

        var moderatorCreate = await moderator.PostAsJsonAsync(
            "/api/v1/animals", CreateRequest("Модератор"), TestJson.Options);
        Assert.Equal(HttpStatusCode.Created, moderatorCreate.StatusCode);
        var created = await moderatorCreate.Content.ReadFromJsonAsync<AnimalDto>(TestJson.Options);

        Assert.Equal(HttpStatusCode.Forbidden, (await user.PutAsJsonAsync(
            $"/api/v1/animals/{created!.Id}", CreateRequest("Правка"), TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await moderator.PutAsJsonAsync(
            $"/api/v1/animals/{created.Id}", CreateRequest("Правка модератора"), TestJson.Options)).StatusCode);

        var adminCreate = await admin.PostAsJsonAsync(
            "/api/v1/animals", CreateRequest("Админ"), TestJson.Options);
        var adminAnimal = await adminCreate.Content.ReadFromJsonAsync<AnimalDto>(TestJson.Options);

        Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync(
            $"/api/v1/animals/{adminAnimal!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(
            $"/api/v1/animals/{adminAnimal.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.DeleteAsync(
            $"/api/v1/animals/{created.Id}")).StatusCode);
    }
}
