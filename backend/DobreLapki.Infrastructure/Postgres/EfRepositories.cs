using DobreLapki.Domain.Common;
using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Repositories;
using DobreLapki.Domain.Security;
using DobreLapki.Domain.Validation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DobreLapki.Infrastructure.Postgres;

/// <summary>Плоская запись таблицы users: доменная сущность остаётся «чистой».</summary>
internal sealed class UserRecord
{
    /// <summary>Идентификатор.</summary>
    public int Id { get; set; }

    /// <summary>Имя.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Email (уникальный без учёта регистра).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Телефон.</summary>
    public string Phone { get; set; } = string.Empty;

    /// <summary>Ссылка на аватар.</summary>
    public string Avatar { get; set; } = string.Empty;

    /// <summary>Хеш пароля.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Соль пароля.</summary>
    public string PasswordSalt { get; set; } = string.Empty;

    /// <summary>Роль (user/moderator/admin).</summary>
    public string Role { get; set; } = "user";

    /// <summary>Заблокирован ли аккаунт.</summary>
    public bool IsBlocked { get; set; }

    /// <summary>Дата регистрации (UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Плоская запись таблицы favorites.</summary>
internal sealed class FavoriteRecord
{
    /// <summary>Идентификатор животного (он же первичный ключ).</summary>
    public int AnimalId { get; set; }

    /// <summary>Порядок добавления; заполняется identity-колонкой.</summary>
    public long Position { get; set; }
}

/// <summary>
/// Контекст EF Core. Схема создана SQL-скриптами, поэтому миграции не используются.
/// </summary>
internal sealed class DobreLapkiDbContext(DbContextOptions<DobreLapkiDbContext> options)
    : DbContext(options)
{
    /// <summary>Пользователи.</summary>
    public DbSet<UserRecord> Users => Set<UserRecord>();

    /// <summary>Избранное (глобальное, без привязки к пользователю).</summary>
    public DbSet<FavoriteRecord> Favorites => Set<FavoriteRecord>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserRecord>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(x => x.Id);
        });

        modelBuilder.Entity<FavoriteRecord>(entity =>
        {
            entity.ToTable("favorites");
            entity.HasKey(x => x.AnimalId);
            // position — GENERATED ALWAYS AS IDENTITY: EF не должен вставлять значение сам.
            entity.Property(x => x.Position).UseIdentityAlwaysColumn();
            entity.HasIndex(x => x.Position);
        });

        // Name -> name, PasswordHash -> password_hash и т. д.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            property.SetColumnName(ToSnakeCase(property.Name));
        }
    }

    private static string ToSnakeCase(string name) =>
        string.Concat(name.Select((character, index) =>
            index > 0 && char.IsUpper(character)
                ? "_" + char.ToLowerInvariant(character)
                : char.ToLowerInvariant(character).ToString()));
}

/// <summary>Реализация хранилища пользователей на EF Core (плоская таблица без join'ов).</summary>
internal sealed class EfUserRepository(DobreLapkiDbContext db) : IUserRepository
{
    /// <inheritdoc />
    public Task<PagedResult<User>> GetPagedAsync(
        int page, int pageSize, CancellationToken cancellationToken) =>
        GetPagedAsync(page, pageSize, null, cancellationToken);

    /// <inheritdoc />
    public async Task<PagedResult<User>> GetPagedAsync(
        int page, int pageSize, string? search, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(user =>
                user.Name.ToLower().Contains(term) ||
                user.Email.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var records = await query
            .OrderByDescending(user => user.CreatedAt)
            .ThenByDescending(user => user.Id)
            .Skip(PaginationGuard.Skip(page, pageSize))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = records.Select(ToDomain).ToList();
        return new PagedResult<User>(items, page, pageSize, total);
    }

    /// <inheritdoc />
    public async Task<User?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var record = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == id, cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    /// <inheritdoc />
    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var record = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Email.ToLower() == normalized, cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    /// <inheritdoc />
    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken)
    {
        var record = ToRecord(user);
        db.Users.Add(record);
        await db.SaveChangesAsync(cancellationToken);

        user.Id = record.Id;
        return user;
    }

    /// <inheritdoc />
    public async Task<User?> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        var record = await db.Users
            .FirstOrDefaultAsync(item => item.Id == user.Id, cancellationToken);

        if (record is null)
        {
            return null;
        }

        record.Name = user.Name;
        record.Email = user.Email;
        record.Phone = user.Phone;
        record.Avatar = user.Avatar;
        record.PasswordHash = user.PasswordHash;
        record.PasswordSalt = user.PasswordSalt;
        record.Role = UserRoles.FromRole(user.Role);
        record.IsBlocked = user.IsBlocked;

        await db.SaveChangesAsync(cancellationToken);
        return user;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        await db.Users.Where(user => user.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    private static User ToDomain(UserRecord record) => new()
    {
        Id = record.Id,
        Name = record.Name,
        Email = record.Email,
        Phone = record.Phone,
        Avatar = record.Avatar,
        PasswordHash = record.PasswordHash,
        PasswordSalt = record.PasswordSalt,
        Role = UserRoles.ToRole(record.Role),
        IsBlocked = record.IsBlocked,
        CreatedAt = record.CreatedAt,
    };

    private static UserRecord ToRecord(User user) => new()
    {
        Id = user.Id,
        Name = user.Name,
        Email = user.Email,
        Phone = user.Phone,
        Avatar = user.Avatar,
        PasswordHash = user.PasswordHash,
        PasswordSalt = user.PasswordSalt,
        Role = UserRoles.FromRole(user.Role),
        IsBlocked = user.IsBlocked,
        CreatedAt = user.CreatedAt,
    };
}

/// <summary>Реализация хранилища избранного на EF Core (таблица-связка без join'ов).</summary>
internal sealed class EfFavoritesRepository(DobreLapkiDbContext db) : IFavoritesRepository
{
    /// <inheritdoc />
    public async Task<PagedResult<int>> GetPagedAsync(
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await db.Favorites.CountAsync(cancellationToken);
        var items = await db.Favorites
            .AsNoTracking()
            .OrderBy(favorite => favorite.Position)
            .Skip(PaginationGuard.Skip(page, pageSize))
            .Take(pageSize)
            .Select(favorite => favorite.AnimalId)
            .ToListAsync(cancellationToken);

        return new PagedResult<int>(items, page, pageSize, total);
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(int animalId, CancellationToken cancellationToken) =>
        db.Favorites.AnyAsync(favorite => favorite.AnimalId == animalId, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> AddAsync(int animalId, CancellationToken cancellationToken)
    {
        if (await ExistsAsync(animalId, cancellationToken))
        {
            return false;
        }

        db.Favorites.Add(new FavoriteRecord { AnimalId = animalId });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
                  {
                      SqlState: PostgresErrorCodes.UniqueViolation
                  })
        {
            // Параллельный запрос успел добавить то же животное — для API это «уже в избранном».
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(int animalId, CancellationToken cancellationToken) =>
        await db.Favorites
            .Where(favorite => favorite.AnimalId == animalId)
            .ExecuteDeleteAsync(cancellationToken) > 0;
}
