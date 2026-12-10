using DobreLapki.Domain.Common;
using DobreLapki.Domain.Entities;
using DobreLapki.Domain.Enums;
using DobreLapki.Domain.Repositories;
using DobreLapki.Domain.Validation;
using Npgsql;

namespace DobreLapki.Infrastructure.Postgres;

/// <summary>
/// Реализация хранилища заявок на чистом SQL через Npgsql.
/// Каждая заявка возвращается вместе с животным и его фотографиями: DTO заявки
/// содержит полное DTO животного, поэтому репозиторий собирает агрегат сам.
/// </summary>
internal sealed class SqlApplicationRepository(NpgsqlDataSource dataSource) : IApplicationRepository
{
    private const string Columns =
        "id, animal_id, user_id, status, full_name, email, phone, about, created_at";

    /// <inheritdoc />
    public async Task<PagedResult<AdoptionApplication>> GetPagedAsync(
        int page, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken)
    {
        var filter = status is null ? string.Empty : " WHERE status = @status";
        int total;

        await using (var countCommand = dataSource.CreateCommand(
            $"SELECT count(*) FROM adoption_applications{filter}"))
        {
            if (status is not null)
            {
                countCommand.Parameters.AddWithValue("status", DbEnums.ToDb(status.Value));
            }

            total = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken));
        }

        var rows = new List<Row>();
        await using (var command = dataSource.CreateCommand(
            $"""
            SELECT {Columns}
            FROM adoption_applications{filter}
            ORDER BY created_at DESC, id DESC
            LIMIT @take OFFSET @skip
            """))
        {
            if (status is not null)
            {
                command.Parameters.AddWithValue("status", DbEnums.ToDb(status.Value));
            }

            command.Parameters.AddWithValue("take", pageSize);
            command.Parameters.AddWithValue("skip", PaginationGuard.Skip(page, pageSize));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(ReadRow(reader));
            }
        }

        var items = await BuildAggregatesAsync(rows, cancellationToken);
        return new PagedResult<AdoptionApplication>(items, page, pageSize, total);
    }

    /// <inheritdoc />
    public async Task<PagedResult<AdoptionApplication>> GetForUserAsync(
        int userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        int total;
        await using (var countCommand = dataSource.CreateCommand(
            "SELECT count(*) FROM adoption_applications WHERE user_id = @user_id"))
        {
            countCommand.Parameters.AddWithValue("user_id", userId);
            total = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken));
        }

        var rows = new List<Row>();
        await using (var command = dataSource.CreateCommand(
            $"""
            SELECT {Columns}
            FROM adoption_applications
            WHERE user_id = @user_id
            ORDER BY created_at DESC, id DESC
            LIMIT @take OFFSET @skip
            """))
        {
            command.Parameters.AddWithValue("user_id", userId);
            command.Parameters.AddWithValue("take", pageSize);
            command.Parameters.AddWithValue("skip", PaginationGuard.Skip(page, pageSize));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(ReadRow(reader));
            }
        }

        var items = await BuildAggregatesAsync(rows, cancellationToken);
        return new PagedResult<AdoptionApplication>(items, page, pageSize, total);
    }

    /// <inheritdoc />
    public async Task<AdoptionApplication?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        Row? row = null;

        await using (var command = dataSource.CreateCommand(
            $"""
            SELECT {Columns}
            FROM adoption_applications
            WHERE id = @id
            """))
        {
            command.Parameters.AddWithValue("id", id);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                row = ReadRow(reader);
            }
        }

        if (row is null)
        {
            return null;
        }

        var items = await BuildAggregatesAsync(new[] { row }, cancellationToken);
        return items[0];
    }

    /// <inheritdoc />
    public async Task<bool> ExistsPendingAsync(
        int animalId, string email, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            SELECT EXISTS (
                SELECT 1
                FROM adoption_applications
                WHERE animal_id = @animal_id
                  AND status = 'pending'
                  AND lower(email) = lower(@email))
            """);
        command.Parameters.AddWithValue("animal_id", animalId);
        command.Parameters.AddWithValue("email", email);

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <inheritdoc />
    public async Task<AdoptionApplication> CreateAsync(
        AdoptionApplication application, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int id;
        await using (var command = new NpgsqlCommand(
            """
            INSERT INTO adoption_applications
                (animal_id, user_id, status, full_name, email, phone, about, created_at)
            VALUES
                (@animal_id, @user_id, @status, @full_name, @email, @phone, @about, @created_at)
            RETURNING id
            """,
            connection,
            transaction))
        {
            command.Parameters.AddWithValue("animal_id", application.Animal.Id);
            command.Parameters.AddWithValue(
                "user_id", (object?)application.UserId ?? DBNull.Value);
            command.Parameters.AddWithValue("status", DbEnums.ToDb(application.Status));
            command.Parameters.AddWithValue("full_name", application.FullName);
            command.Parameters.AddWithValue("email", application.Email);
            command.Parameters.AddWithValue("phone", application.Phone);
            command.Parameters.AddWithValue("about", application.About);
            command.Parameters.AddWithValue("created_at", application.CreatedAt.ToUniversalTime());
            id = (int)(await command.ExecuteScalarAsync(cancellationToken))!;
        }

        await transaction.CommitAsync(cancellationToken);

        var animals = await AnimalRows.LoadAnimalsAsync(
            dataSource, new[] { application.Animal.Id }, cancellationToken);
        if (!animals.TryGetValue(application.Animal.Id, out var animal))
        {
            // FK гарантирует существование животного; ветка защищает от гонки удаления.
            throw new NotFoundException(
                $"Животное с идентификатором {application.Animal.Id} не найдено.");
        }

        application.Id = id;
        application.Animal = animal;
        return application;
    }

    /// <inheritdoc />
    public async Task<AdoptionApplication?> UpdateAsync(
        AdoptionApplication application, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            int affected;
            await using (var command = new NpgsqlCommand(
                """
                UPDATE adoption_applications SET
                    user_id = @user_id,
                    status = @status,
                    full_name = @full_name,
                    email = @email,
                    phone = @phone,
                    about = @about
                WHERE id = @id
                """,
                connection,
                transaction))
            {
                command.Parameters.AddWithValue(
                    "user_id", (object?)application.UserId ?? DBNull.Value);
                command.Parameters.AddWithValue("status", DbEnums.ToDb(application.Status));
                command.Parameters.AddWithValue("full_name", application.FullName);
                command.Parameters.AddWithValue("email", application.Email);
                command.Parameters.AddWithValue("phone", application.Phone);
                command.Parameters.AddWithValue("about", application.About);
                command.Parameters.AddWithValue("id", application.Id);
                affected = await command.ExecuteNonQueryAsync(cancellationToken);
            }

            if (affected == 0)
            {
                return null;
            }

            await transaction.CommitAsync(cancellationToken);
        }

        return await GetByIdAsync(application.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            "DELETE FROM adoption_applications WHERE id = @id");
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private async Task<IReadOnlyList<AdoptionApplication>> BuildAggregatesAsync(
        IReadOnlyCollection<Row> rows, CancellationToken cancellationToken)
    {
        var animalIds = rows.Select(row => row.AnimalId).Distinct().ToArray();
        var animals = await AnimalRows.LoadAnimalsAsync(dataSource, animalIds, cancellationToken);

        var result = new List<AdoptionApplication>(rows.Count);
        foreach (var row in rows)
        {
            if (!animals.TryGetValue(row.AnimalId, out var animal))
            {
                // При ON DELETE CASCADE заявка исчезает вместе с животным,
                // поэтому сюда можно попасть только при рассогласовании данных.
                throw new NotFoundException(
                    $"Животное с идентификатором {row.AnimalId} не найдено для заявки {row.Id}.");
            }

            result.Add(new AdoptionApplication
            {
                Id = row.Id,
                Animal = animal,
                UserId = row.UserId,
                Status = row.Status,
                FullName = row.FullName,
                Email = row.Email,
                Phone = row.Phone,
                About = row.About,
                CreatedAt = row.CreatedAt,
            });
        }

        return result;
    }

    private static Row ReadRow(NpgsqlDataReader reader) => new(
        reader.GetInt32(0),
        reader.GetInt32(1),
        reader.IsDBNull(2) ? null : reader.GetInt32(2),
        DbEnums.ApplicationStatusFromDb(reader.GetString(3)),
        reader.GetString(4),
        reader.GetString(5),
        reader.GetString(6),
        reader.GetString(7),
        DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc));

    private sealed record Row(
        int Id,
        int AnimalId,
        int? UserId,
        ApplicationStatus Status,
        string FullName,
        string Email,
        string Phone,
        string About,
        DateTime CreatedAt);
}
