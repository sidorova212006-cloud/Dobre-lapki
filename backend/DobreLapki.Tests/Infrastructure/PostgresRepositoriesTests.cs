using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Enums;
using DobreLapki.Domain.Repositories;
using DobreLapki.Infrastructure.Postgres;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DobreLapki.Tests.Infrastructure;

/// <summary>
/// Регрессионный тест SQL/EF-репозиториев на реальной PostgreSQL.
/// Строка подключения берётся из переменной окружения
/// DOBRE_LAPKI_TEST_CONNECTION (её задаёт только CI-джоба api-postgres);
/// без неё каждый тест честно скипается.
/// </summary>
public sealed class PostgresRepositoriesTests
{
    private const string ConnectionEnv = "DOBRE_LAPKI_TEST_CONNECTION";

    /// <summary>Дата «из будущего»: собственные строки тестов всегда новее сид-данных.</summary>
    private static readonly DateTime Future = new(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Постраничная выдача заявок: собственные заявки возвращаются от новых к старым,
    /// а следующая страница продолжает выборку.
    /// </summary>
    [SkippableFact]
    public async Task ApplicationRepository_GetPaged_ReturnsNewestFirst()
    {
        Skip.IfNot(TryGetConnection(out var connectionString), SkipReason);

        using var provider = CreateProvider(connectionString!);
        using var scope = provider.CreateScope();
        var applications = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
        var animals = scope.ServiceProvider.GetRequiredService<IAnimalRepository>();

        var animal = await CreateAnimalAsync(animals, "Заявки");
        try
        {
            var older = await applications.CreateAsync(
                NewApplication(animal, ApplicationStatus.Pending, Future), default);
            var middle = await applications.CreateAsync(
                NewApplication(animal, ApplicationStatus.Pending, Future.AddSeconds(1)), default);
            var newest = await applications.CreateAsync(
                NewApplication(animal, ApplicationStatus.Approved, Future.AddSeconds(2)), default);

            var firstPage = await applications.GetPagedAsync(1, 2, null, default);

            Assert.Equal(newest.Id, firstPage.Items[0].Id);
            Assert.Equal(middle.Id, firstPage.Items[1].Id);
            Assert.Equal(ApplicationStatus.Approved, firstPage.Items[0].Status);
            Assert.True(firstPage.TotalCount >= 3);

            var secondPage = await applications.GetPagedAsync(2, 2, null, default);
            Assert.Contains(secondPage.Items, item => item.Id == older.Id);
        }
        finally
        {
            await animals.DeleteAsync(animal.Id, default);
        }
    }

    /// <summary>
    /// Фильтр по статусу сужает выборку в БД: заявка другого статуса в неё не попадает.
    /// </summary>
    [SkippableFact]
    public async Task ApplicationRepository_GetPaged_FiltersByStatus()
    {
        Skip.IfNot(TryGetConnection(out var connectionString), SkipReason);

        using var provider = CreateProvider(connectionString!);
        using var scope = provider.CreateScope();
        var applications = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
        var animals = scope.ServiceProvider.GetRequiredService<IAnimalRepository>();

        var animal = await CreateAnimalAsync(animals, "Статус");
        try
        {
            var pending = await applications.CreateAsync(
                NewApplication(animal, ApplicationStatus.Pending, Future), default);
            var approved = await applications.CreateAsync(
                NewApplication(animal, ApplicationStatus.Approved, Future.AddSeconds(1)), default);

            var page = await applications.GetPagedAsync(1, 10, ApplicationStatus.Pending, default);

            Assert.Contains(page.Items, item => item.Id == pending.Id);
            Assert.DoesNotContain(page.Items, item => item.Id == approved.Id);
            Assert.All(page.Items, item => Assert.Equal(ApplicationStatus.Pending, item.Status));
        }
        finally
        {
            await animals.DeleteAsync(animal.Id, default);
        }
    }

    /// <summary>
    /// Заявки конкретного пользователя фильтруются по user_id и не содержат чужих записей.
    /// </summary>
    [SkippableFact]
    public async Task ApplicationRepository_GetForUser_ReturnsOnlyUserApplications()
    {
        Skip.IfNot(TryGetConnection(out var connectionString), SkipReason);

        using var provider = CreateProvider(connectionString!);
        using var scope = provider.CreateScope();
        var applications = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
        var animals = scope.ServiceProvider.GetRequiredService<IAnimalRepository>();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var animal = await CreateAnimalAsync(animals, "Автор");
        var owner = await CreateUserAsync(users, UserRole.User);
        var stranger = await CreateUserAsync(users, UserRole.User);
        try
        {
            var own = await applications.CreateAsync(
                NewApplication(animal, ApplicationStatus.Pending, Future, userId: owner.Id), default);
            var foreign = await applications.CreateAsync(
                NewApplication(animal, ApplicationStatus.Pending, Future.AddSeconds(1), userId: stranger.Id),
                default);

            var page = await applications.GetForUserAsync(owner.Id, 1, 100, default);

            Assert.Contains(page.Items, item => item.Id == own.Id);
            Assert.DoesNotContain(page.Items, item => item.Id == foreign.Id);
            Assert.All(page.Items, item => Assert.Equal(owner.Id, item.UserId));
            Assert.Equal(1, page.TotalCount);
        }
        finally
        {
            await animals.DeleteAsync(animal.Id, default);
            await users.DeleteAsync(owner.Id, default);
            await users.DeleteAsync(stranger.Id, default);
        }
    }

    /// <summary>
    /// EF-репозиторий пользователей: поиск по имени/email, чтение роли и блокировки
    /// из реальных колонок БД.
    /// </summary>
    [SkippableFact]
    public async Task UserRepository_GetPaged_SearchesAndRoundTripsRoleAndBlocking()
    {
        Skip.IfNot(TryGetConnection(out var connectionString), SkipReason);

        using var provider = CreateProvider(connectionString!);
        using var scope = provider.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var token = NewToken();
        var blockedModerator = await users.CreateAsync(
            NewUser($"Модератор-{token}", $"moderator-{token}@example.com", UserRole.Moderator, isBlocked: true),
            default);
        var activeUser = await users.CreateAsync(
            NewUser($"Пользователь-{token}", $"user-{token}@example.com", UserRole.User, isBlocked: false),
            default);
        try
        {
            var page = await users.GetPagedAsync(1, 10, token, default);

            Assert.Equal(2, page.TotalCount);
            Assert.Contains(page.Items, user => user.Id == blockedModerator.Id);
            Assert.Contains(page.Items, user => user.Id == activeUser.Id);

            var found = await users.GetByEmailAsync(
                $"MODERATOR-{token}@example.com", default);

            Assert.NotNull(found);
            Assert.Equal(UserRole.Moderator, found!.Role);
            Assert.True(found.IsBlocked);
            Assert.Equal($"moderator-{token}@example.com", found.Email);

            var active = await users.GetByIdAsync(activeUser.Id, default);
            Assert.NotNull(active);
            Assert.Equal(UserRole.User, active!.Role);
            Assert.False(active.IsBlocked);
        }
        finally
        {
            await users.DeleteAsync(blockedModerator.Id, default);
            await users.DeleteAsync(activeUser.Id, default);
        }
    }

    private static string SkipReason =>
        $"Переменная окружения {ConnectionEnv} не задана — тест на реальной PostgreSQL пропущен.";

    private static bool TryGetConnection(out string? connectionString)
    {
        connectionString = Environment.GetEnvironmentVariable(ConnectionEnv);
        return !string.IsNullOrWhiteSpace(connectionString);
    }

    /// <summary>
    /// Поднимает репозитории так же, как это делает AddPostgresPersistence в приложении.
    /// </summary>
    private static ServiceProvider CreateProvider(string connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = connectionString
            })
            .Build();

        var services = new ServiceCollection();
        services.AddPostgresPersistence(configuration);
        return services.BuildServiceProvider();
    }

    private static async Task<Animal> CreateAnimalAsync(IAnimalRepository repository, string prefix)
    {
        var token = NewToken();
        var animal = new Animal
        {
            Name = $"{prefix}-{token}",
            Type = AnimalType.Cat,
            Gender = AnimalGender.Female,
            AgeYears = 2.5,
            Breed = "Тестовая порода",
            Description = "Животное, созданное регрессионным тестом PostgreSQL.",
            Photos = new List<string>(),
            Health = "в норме",
            Sterilized = true,
            Vaccinated = true,
            ArrivedAt = new DateOnly(2026, 1, 1)
        };

        return await repository.CreateAsync(animal, default);
    }

    private static async Task<User> CreateUserAsync(IUserRepository repository, UserRole role) =>
        await repository.CreateAsync(
            NewUser($"Тестовый пользователь-{NewToken()}", $"user-{NewToken()}@example.com", role, false),
            default);

    private static User NewUser(string name, string email, UserRole role, bool isBlocked) => new()
    {
        Name = name,
        Email = email,
        Phone = "+7 900 000-00-00",
        Avatar = string.Empty,
        PasswordHash = "test-hash",
        PasswordSalt = "test-salt",
        Role = role,
        IsBlocked = isBlocked,
        CreatedAt = DateTimeOffset.UtcNow
    };

    private static AdoptionApplication NewApplication(
        Animal animal,
        ApplicationStatus status,
        DateTime createdAt,
        int? userId = null) => new()
    {
        Animal = animal,
        UserId = userId,
        Status = status,
        FullName = "Тестовый Заявитель",
        Email = $"application-{NewToken()}@example.com",
        Phone = "+7 900 000-00-00",
        About = "Заявка, созданная регрессионным тестом PostgreSQL.",
        CreatedAt = createdAt
    };

    private static string NewToken() => Guid.NewGuid().ToString("N");
}
