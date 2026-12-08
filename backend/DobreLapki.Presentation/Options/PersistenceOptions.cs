using System.ComponentModel.DataAnnotations;

namespace DobreLapki.Presentation.Options;

/// <summary>
/// Провайдер хранилища: PostgreSQL (боевой режим) или in-memory-заглушка
/// (тесты, запуск без БД).
/// </summary>
public sealed class PersistenceOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Persistence";

    /// <summary>Имя провайдера: Postgres (по умолчанию) или InMemory.</summary>
    [Required(ErrorMessage = "Persistence:Provider обязателен.")]
    public string Provider { get; set; } = "Postgres";
}
