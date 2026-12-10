using DobreLapki.Domain.Repositories;
using DobreLapki.Infrastructure.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DobreLapki.Tests.Integration;

/// <summary>
/// Фабрика приложения для интеграционных тестов: каждый экземпляр получает
/// собственные in-memory-репозитории с демонстрационными данными.
/// </summary>
public sealed class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    static TestWebApplicationFactory()
    {
        // Провайдер выбирается при регистрации сервисов, то есть раньше, чем
        // WebApplicationFactory применяет ConfigureTestServices. Переменная
        // окружения доступна уже в WebApplication.CreateBuilder, поэтому тесты
        // гарантированно идут на in-memory-заглушке, а не на PostgreSQL.
        Environment.SetEnvironmentVariable("Persistence__Provider", "InMemory");
        Environment.SetEnvironmentVariable(
            "Auth__Jwt__Key", "integration-test-signing-key-at-least-32-characters");
        Environment.SetEnvironmentVariable("Auth__Jwt__Issuer", "DobreLapki");
        Environment.SetEnvironmentVariable("Auth__Jwt__Audience", "DobreLapkiClient");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAnimalRepository>();
            services.RemoveAll<IApplicationRepository>();
            services.RemoveAll<IUserRepository>();
            services.RemoveAll<IFavoritesRepository>();

            services.AddSingleton<IAnimalRepository, InMemoryAnimalRepository>();
            services.AddSingleton<IApplicationRepository, InMemoryApplicationRepository>();
            services.AddSingleton<IUserRepository, InMemoryUserRepository>();
            services.AddSingleton<IFavoritesRepository, InMemoryFavoritesRepository>();
        });
    }
}
