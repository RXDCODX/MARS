namespace MARS.Tekken.Domain.Entities;

/// <summary>Изменение очков ранга между двумя снимками профиля.</summary>
public sealed class RankPointChange
{
    public long Id { get; set; }

    public string PolarisId { get; set; } = string.Empty;

    /// <summary>Знаковая дельта: плюс — получено, минус — потеряно.</summary>
    public int Delta { get; set; }

    public string? CharaId { get; set; }

    public DateTimeOffset ObservedAtUtc { get; set; }

    /// <summary>Заполнен, когда между опросами был ровно один новый ranked-бой.</summary>
    public string? BattleId { get; set; }

    /// <summary><c>single</c>, <c>batch</c> или <c>profile</c>.</summary>
    public string Kind { get; set; } = "profile";
}
