using DobreLapki.Domain.Entities;
using Npgsql;

namespace DobreLapki.Infrastructure.Postgres;

/// <summary>
/// Общие операции чтения животных и их фотографий для SQL-репозиториев.
/// Колонки животного всегда выбираются в одном и том же порядке (<see cref="Columns"/>).
/// </summary>
internal static class AnimalRows
{
    /// <summary>Список колонок животного с алиасом таблицы <c>a</c>.</summary>
    public const string Columns =
        "a.id, a.name, a.type, a.gender, a.age_years, a.breed, a.description, " +
        "a.health, a.sterilized, a.vaccinated, a.arrived_at";

    /// <summary>Читает животное из текущей строки reader'а (без фотографий).</summary>
    public static Animal ReadAnimal(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetInt32(0),
        Name = reader.GetString(1),
        Type = DbEnums.AnimalTypeFromDb(reader.GetString(2)),
        Gender = DbEnums.AnimalGenderFromDb(reader.GetString(3)),
        AgeYears = reader.GetDouble(4),
        Breed = reader.GetString(5),
        Description = reader.GetString(6),
        Health = reader.GetString(7),
        Sterilized = reader.GetBoolean(8),
        Vaccinated = reader.GetBoolean(9),
        ArrivedAt = reader.GetFieldValue<DateOnly>(10),
    };

    /// <summary>
    /// Пакетно загружает фотографии указанных животных и раскладывает их по animal_id.
    /// Порядок внутри списка сохраняется благодаря сортировке по <c>position</c>.
    /// </summary>
    public static async Task<Dictionary<int, List<string>>> LoadPhotosAsync(
        NpgsqlDataSource dataSource,
        IReadOnlyCollection<int> animalIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, List<string>>();
        if (animalIds.Count == 0)
        {
            return result;
        }

        await using var command = dataSource.CreateCommand(
            """
            SELECT animal_id, url
            FROM animal_photos
            WHERE animal_id = ANY(@ids)
            ORDER BY animal_id, position
            """);
        command.Parameters.AddWithValue("ids", animalIds.ToArray());

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var animalId = reader.GetInt32(0);
            if (!result.TryGetValue(animalId, out var photos))
            {
                photos = new List<string>();
                result[animalId] = photos;
            }

            photos.Add(reader.GetString(1));
        }

        return result;
    }

    /// <summary>
    /// Загружает животных по идентификаторам вместе с фотографиями.
    /// Заявки используют этот метод, чтобы отдать вложенное DTO животного с галереей.
    /// </summary>
    public static async Task<Dictionary<int, Animal>> LoadAnimalsAsync(
        NpgsqlDataSource dataSource,
        IReadOnlyCollection<int> animalIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, Animal>();
        if (animalIds.Count == 0)
        {
            return result;
        }

        await using (var command = dataSource.CreateCommand(
            $"""
            SELECT {Columns}
            FROM animals a
            WHERE a.id = ANY(@ids)
            """))
        {
            command.Parameters.AddWithValue("ids", animalIds.ToArray());

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var animal = ReadAnimal(reader);
                result[animal.Id] = animal;
            }
        }

        var photos = await LoadPhotosAsync(dataSource, result.Keys.ToArray(), cancellationToken);
        foreach (var animal in result.Values)
        {
            animal.Photos = photos.TryGetValue(animal.Id, out var list) ? list : new List<string>();
        }

        return result;
    }
}
