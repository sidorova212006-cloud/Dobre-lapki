using DobreLapki.Domain.Common;
using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Enums;
using DobreLapki.Domain.Filters;
using DobreLapki.Domain.Repositories;
using DobreLapki.Domain.Validation;
using Npgsql;

namespace DobreLapki.Infrastructure.Postgres;

/// <summary>
/// Реализация хранилища животных на чистом SQL через Npgsql.
/// Выбрана вместо EF Core из-за связи 1:N с фотографиями, динамических фильтров
/// и пакетной загрузки фото для страницы каталога.
/// </summary>
internal sealed class SqlAnimalRepository(NpgsqlDataSource dataSource) : IAnimalRepository
{
    /// <summary>SQLSTATE «объект не существует» — им PostgreSQL отвечает на отсутствующую коллацию.</summary>
    private const string UndefinedObjectSqlState = "42704";

    /// <summary>
    /// Доступность ICU-коллации ru-RU-x-icu. Если сервер собран без неё,
    /// сортировка по кличке переключается на lower(name) (см. §9.2 спецификации).
    /// </summary>
    private static volatile bool _nameCollationAvailable = true;

    private const string NameCollationOrder = "ORDER BY a.name COLLATE \"ru-RU-x-icu\", a.id";
    private const string NameFallbackOrder = "ORDER BY lower(a.name), a.id";

    /// <inheritdoc />
    public async Task<PagedResult<Animal>> GetPagedAsync(
        AnimalFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var where = BuildWhere(filter);

        int total;
        await using (var countCommand = dataSource.CreateCommand(
            $"SELECT count(*) FROM animals a WHERE {where}"))
        {
            BindFilter(countCommand, filter);
            total = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken));
        }

        List<Animal> items;
        try
        {
            items = await ReadPageAsync(where, BuildOrder(filter.Sort), filter, page, pageSize, cancellationToken);
        }
        catch (PostgresException exception)
            when (filter.Sort == AnimalSort.Name &&
                  _nameCollationAvailable &&
                  exception.SqlState == UndefinedObjectSqlState)
        {
            // Коллации нет в нестандартной сборке PostgreSQL — фиксируем fallback и повторяем запрос.
            _nameCollationAvailable = false;
            items = await ReadPageAsync(where, NameFallbackOrder, filter, page, pageSize, cancellationToken);
        }

        return new PagedResult<Animal>(items, page, pageSize, total);
    }

    /// <inheritdoc />
    public async Task<Animal?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var animals = await AnimalRows.LoadAnimalsAsync(dataSource, new[] { id }, cancellationToken);
        return animals.TryGetValue(id, out var animal) ? animal : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Animal>> GetPopularAsync(
        int count, CancellationToken cancellationToken)
    {
        var items = new List<Animal>();

        await using (var command = dataSource.CreateCommand(
            $"""
            SELECT {AnimalRows.Columns}
            FROM animals a
            ORDER BY a.arrived_at DESC, a.id DESC
            LIMIT @take
            """))
        {
            command.Parameters.AddWithValue("take", count);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(AnimalRows.ReadAnimal(reader));
            }
        }

        await AttachPhotosAsync(items, cancellationToken);
        return items;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsByNameAndTypeAsync(
        string name, AnimalType type, int? excludeId, CancellationToken cancellationToken)
    {
        var sql =
            "SELECT EXISTS (SELECT 1 FROM animals " +
            "WHERE type = @type AND lower(name) = lower(@name)";

        if (excludeId is not null)
        {
            sql += " AND id <> @excludeId";
        }

        sql += ")";

        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("type", DbEnums.ToDb(type));
        command.Parameters.AddWithValue("name", name);
        if (excludeId is not null)
        {
            command.Parameters.AddWithValue("excludeId", excludeId.Value);
        }

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <inheritdoc />
    public async Task<Animal> CreateAsync(Animal animal, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            int id;
            await using (var command = new NpgsqlCommand(
                """
                INSERT INTO animals
                    (name, type, gender, age_years, breed, description,
                     health, sterilized, vaccinated, arrived_at)
                VALUES
                    (@name, @type, @gender, @age_years, @breed, @description,
                     @health, @sterilized, @vaccinated, @arrived_at)
                RETURNING id
                """,
                connection,
                transaction))
            {
                BindAnimal(command, animal);
                id = (int)(await command.ExecuteScalarAsync(cancellationToken))!;
            }

            await InsertPhotosAsync(connection, transaction, id, animal.Photos, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            animal.Id = id;
            animal.Photos = animal.Photos.ToList();
            return animal;
        }
        catch (PostgresException exception)
            when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("Животное с такой кличкой и видом уже есть в каталоге.");
        }
    }

    /// <inheritdoc />
    public async Task<Animal?> UpdateAsync(Animal animal, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            int affected;
            await using (var command = new NpgsqlCommand(
                """
                UPDATE animals SET
                    name = @name,
                    type = @type,
                    gender = @gender,
                    age_years = @age_years,
                    breed = @breed,
                    description = @description,
                    health = @health,
                    sterilized = @sterilized,
                    vaccinated = @vaccinated,
                    arrived_at = @arrived_at
                WHERE id = @id
                """,
                connection,
                transaction))
            {
                BindAnimal(command, animal);
                command.Parameters.AddWithValue("id", animal.Id);
                affected = await command.ExecuteNonQueryAsync(cancellationToken);
            }

            if (affected == 0)
            {
                // Транзакция откатится при освобождении; сообщаем сервису, что записи нет.
                return null;
            }

            // Фотографии заменяются целиком: стабильный порядок задаёт position identity.
            await using (var deleteCommand = new NpgsqlCommand(
                "DELETE FROM animal_photos WHERE animal_id = @id", connection, transaction))
            {
                deleteCommand.Parameters.AddWithValue("id", animal.Id);
                await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await InsertPhotosAsync(connection, transaction, animal.Id, animal.Photos, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            animal.Photos = animal.Photos.ToList();
            return animal;
        }
        catch (PostgresException exception)
            when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("Животное с такой кличкой и видом уже есть в каталоге.");
        }
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("DELETE FROM animals WHERE id = @id");
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private async Task<List<Animal>> ReadPageAsync(
        string where,
        string order,
        AnimalFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var items = new List<Animal>();

        await using (var command = dataSource.CreateCommand(
            $"""
            SELECT {AnimalRows.Columns}
            FROM animals a
            WHERE {where}
            {order}
            LIMIT @take OFFSET @skip
            """))
        {
            BindFilter(command, filter);
            command.Parameters.AddWithValue("take", pageSize);
            command.Parameters.AddWithValue("skip", PaginationGuard.Skip(page, pageSize));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(AnimalRows.ReadAnimal(reader));
            }
        }

        await AttachPhotosAsync(items, cancellationToken);
        return items;
    }

    private async Task AttachPhotosAsync(List<Animal> animals, CancellationToken cancellationToken)
    {
        var photos = await AnimalRows.LoadPhotosAsync(
            dataSource, animals.Select(animal => animal.Id).ToArray(), cancellationToken);

        foreach (var animal in animals)
        {
            animal.Photos = photos.TryGetValue(animal.Id, out var urls) ? urls : new List<string>();
        }
    }

    private static string BuildWhere(AnimalFilter filter)
    {
        var conditions = new List<string>();

        if (filter.Types.Count > 0)
        {
            conditions.Add("a.type = ANY(@types)");
        }

        if (filter.Genders.Count > 0)
        {
            conditions.Add("a.gender = ANY(@genders)");
        }

        if (filter.Ages.Count > 0)
        {
            // AgeBucket не хранится в БД: корзины переводятся в условия по age_years.
            var ageConditions = new List<string>();
            if (filter.Ages.Contains(AgeBucket.Under1))
            {
                ageConditions.Add("a.age_years < 1");
            }

            if (filter.Ages.Contains(AgeBucket.From1To3))
            {
                ageConditions.Add("(a.age_years >= 1 AND a.age_years <= 3)");
            }

            if (filter.Ages.Contains(AgeBucket.Over3))
            {
                ageConditions.Add("a.age_years > 3");
            }

            conditions.Add($"({string.Join(" OR ", ageConditions)})");
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            conditions.Add("(a.name ILIKE @search OR a.breed ILIKE @search)");
        }

        return conditions.Count == 0 ? "TRUE" : string.Join(" AND ", conditions);
    }

    private static void BindFilter(NpgsqlCommand command, AnimalFilter filter)
    {
        if (filter.Types.Count > 0)
        {
            command.Parameters.AddWithValue(
                "types", filter.Types.Select(DbEnums.ToDb).ToArray());
        }

        if (filter.Genders.Count > 0)
        {
            command.Parameters.AddWithValue(
                "genders", filter.Genders.Select(DbEnums.ToDb).ToArray());
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            command.Parameters.AddWithValue("search", $"%{filter.Search.Trim()}%");
        }
    }

    private static string BuildOrder(AnimalSort sort) => sort switch
    {
        AnimalSort.Oldest => "ORDER BY a.arrived_at ASC, a.id ASC",
        AnimalSort.Name => _nameCollationAvailable ? NameCollationOrder : NameFallbackOrder,
        _ => "ORDER BY a.arrived_at DESC, a.id DESC",
    };

    private static void BindAnimal(NpgsqlCommand command, Animal animal)
    {
        command.Parameters.AddWithValue("name", animal.Name);
        command.Parameters.AddWithValue("type", DbEnums.ToDb(animal.Type));
        command.Parameters.AddWithValue("gender", DbEnums.ToDb(animal.Gender));
        command.Parameters.AddWithValue("age_years", animal.AgeYears);
        command.Parameters.AddWithValue("breed", animal.Breed);
        command.Parameters.AddWithValue("description", animal.Description);
        command.Parameters.AddWithValue("health", animal.Health);
        command.Parameters.AddWithValue("sterilized", animal.Sterilized);
        command.Parameters.AddWithValue("vaccinated", animal.Vaccinated);
        command.Parameters.AddWithValue("arrived_at", animal.ArrivedAt);
    }

    private static async Task InsertPhotosAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        int animalId,
        IEnumerable<string> photos,
        CancellationToken cancellationToken)
    {
        foreach (var url in photos)
        {
            await using var command = new NpgsqlCommand(
                "INSERT INTO animal_photos (animal_id, url) VALUES (@animal_id, @url)",
                connection,
                transaction);
            command.Parameters.AddWithValue("animal_id", animalId);
            command.Parameters.AddWithValue("url", url);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
