using DobreLapki.Domain.Enums;

namespace DobreLapki.Infrastructure.Postgres;

/// <summary>
/// Маппер перечислений домена в текстовые значения колонок БД и обратно.
/// В базе enum'ы хранятся строками в нижнем регистре, значения ограничены CHECK-констрейнтами.
/// </summary>
internal static class DbEnums
{
    /// <summary>Возвращает текстовое значение вида животного для БД.</summary>
    public static string ToDb(AnimalType type) => type switch
    {
        AnimalType.Cat => "cat",
        AnimalType.Dog => "dog",
        AnimalType.Other => "other",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    /// <summary>Восстанавливает вид животного из текстового значения БД.</summary>
    public static AnimalType AnimalTypeFromDb(string value) => value switch
    {
        "cat" => AnimalType.Cat,
        "dog" => AnimalType.Dog,
        "other" => AnimalType.Other,
        _ => throw new InvalidOperationException($"Неизвестный вид животного в БД: {value}."),
    };

    /// <summary>Возвращает текстовое значение пола животного для БД.</summary>
    public static string ToDb(AnimalGender gender) => gender switch
    {
        AnimalGender.Male => "male",
        AnimalGender.Female => "female",
        _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, null),
    };

    /// <summary>Восстанавливает пол животного из текстового значения БД.</summary>
    public static AnimalGender AnimalGenderFromDb(string value) => value switch
    {
        "male" => AnimalGender.Male,
        "female" => AnimalGender.Female,
        _ => throw new InvalidOperationException($"Неизвестный пол животного в БД: {value}."),
    };

    /// <summary>Возвращает текстовое значение статуса заявки для БД.</summary>
    public static string ToDb(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Pending => "pending",
        ApplicationStatus.Approved => "approved",
        ApplicationStatus.Rejected => "rejected",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    /// <summary>Восстанавливает статус заявки из текстового значения БД.</summary>
    public static ApplicationStatus ApplicationStatusFromDb(string value) => value switch
    {
        "pending" => ApplicationStatus.Pending,
        "approved" => ApplicationStatus.Approved,
        "rejected" => ApplicationStatus.Rejected,
        _ => throw new InvalidOperationException($"Неизвестный статус заявки в БД: {value}."),
    };
}
