using System.Net.Http.Json;
using DobreLapki.Presentation.Contracts.Users;

namespace DobreLapki.Tests.Integration;

/// <summary>Хелперы для запросов с cookie-сессией в интеграционных тестах.</summary>
internal static class IntegrationAuth
{
    public static Task<HttpResponseMessage> LoginAsync(
        HttpClient client, string email, string password, bool remember = false) =>
        client.PostAsJsonAsync(
            "/api/v1/users/login",
            new LoginRequest { Email = email, Password = password, Remember = remember },
            TestJson.Options);

    /// <summary>Создаёт клиент, вошедший под указанными учётными данными.</summary>
    public static async Task<HttpClient> LoginAsAsync(
        TestWebApplicationFactory factory, string email, string password)
    {
        var client = factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                AllowAutoRedirect = false
            });
        var response = await LoginAsync(client, email, password);
        response.EnsureSuccessStatusCode();
        return client;
    }
}
