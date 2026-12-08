using DobreLapki.Domain.Enums;
using DobreLapki.Infrastructure.Postgres;

namespace DobreLapki.Tests.Infrastructure;

/// <summary>Проверки маппинга перечислений домена в текстовые значения БД и обратно.</summary>
public sealed class DbEnumsTests
{
    /// <summary>Все виды животных проходят прямой и обратный маппинг без потерь.</summary>
    [Fact]
    public void AnimalType_RoundTrips()
    {
        foreach (var value in Enum.GetValues<AnimalType>())
        {
            Assert.Equal(value, DbEnums.AnimalTypeFromDb(DbEnums.ToDb(value)));
        }
    }

    /// <summary>Все значения пола животного проходят прямой и обратный маппинг без потерь.</summary>
    [Fact]
    public void AnimalGender_RoundTrips()
    {
        foreach (var value in Enum.GetValues<AnimalGender>())
        {
            Assert.Equal(value, DbEnums.AnimalGenderFromDb(DbEnums.ToDb(value)));
        }
    }

    /// <summary>Все статусы заявки проходят прямой и обратный маппинг без потерь.</summary>
    [Fact]
    public void ApplicationStatus_RoundTrips()
    {
        foreach (var value in Enum.GetValues<ApplicationStatus>())
        {
            Assert.Equal(value, DbEnums.ApplicationStatusFromDb(DbEnums.ToDb(value)));
        }
    }

    /// <summary>Enum'ы сохраняются в БД строками нижнего регистра.</summary>
    [Fact]
    public void ToDb_UsesLowerCaseValues()
    {
        Assert.Equal("cat", DbEnums.ToDb(AnimalType.Cat));
        Assert.Equal("female", DbEnums.ToDb(AnimalGender.Female));
        Assert.Equal("approved", DbEnums.ToDb(ApplicationStatus.Approved));
    }

    /// <summary>Неизвестный вид животного из БД вызывает понятную ошибку.</summary>
    [Fact]
    public void AnimalTypeFromDb_UnknownValue_Throws()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DbEnums.AnimalTypeFromDb("bird"));

        Assert.Contains("bird", exception.Message);
    }

    /// <summary>Неизвестный пол животного из БД вызывает понятную ошибку.</summary>
    [Fact]
    public void AnimalGenderFromDb_UnknownValue_Throws()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DbEnums.AnimalGenderFromDb("unknown"));

        Assert.Contains("unknown", exception.Message);
    }

    /// <summary>Неизвестный статус заявки из БД вызывает понятную ошибку.</summary>
    [Fact]
    public void ApplicationStatusFromDb_UnknownValue_Throws()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DbEnums.ApplicationStatusFromDb("cancelled"));

        Assert.Contains("cancelled", exception.Message);
    }
}
