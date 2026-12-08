using DobreLapki.Infrastructure.Postgres;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DobreLapki.Tests.Infrastructure;

/// <summary>Проверки регистрации PostgreSQL-хранилища в DI.</summary>
public sealed class PostgresSetupTests
{
    /// <summary>Без строки подключения регистрация падает с понятным сообщением.</summary>
    [Fact]
    public void AddPostgresPersistence_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddPostgresPersistence(configuration));

        Assert.Contains("ConnectionStrings:Default", exception.Message);
    }
}
