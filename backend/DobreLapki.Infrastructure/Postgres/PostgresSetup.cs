using DobreLapki.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DobreLapki.Infrastructure.Postgres;

/// <summary>Регистрация PostgreSQL-хранилища в DI-контейнере.</summary>
public static class PostgresServiceCollectionExtensions
{
    /// <summary>
    /// Подключает PostgreSQL вместо in-memory-заглушки:
    /// чистый SQL (Npgsql) — животные и заявки; Entity Framework Core — пользователи и избранное.
    /// Строка подключения: ConnectionStrings:Default (appsettings.Secrets.json / переменные окружения).
    /// </summary>
    /// <param name="services">Коллекция сервисов приложения.</param>
    /// <param name="configuration">Конфигурация приложения.</param>
    public static IServiceCollection AddPostgresPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Не задана строка подключения ConnectionStrings:Default.");

        // Фабрика, а не готовый экземпляр: контейнер сам освободит пул соединений
        // при остановке приложения.
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddDbContext<DobreLapkiDbContext>(options => options.UseNpgsql(connectionString));

        services.AddScoped<IAnimalRepository, SqlAnimalRepository>();
        services.AddScoped<IApplicationRepository, SqlApplicationRepository>();
        services.AddScoped<IUserRepository, EfUserRepository>();
        services.AddScoped<IFavoritesRepository, EfFavoritesRepository>();

        return services;
    }
}
