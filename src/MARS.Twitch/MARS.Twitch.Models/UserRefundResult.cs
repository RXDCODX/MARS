namespace MARS.Twitch.Models;

/// <summary>
/// Итог возврата всех ожидающих погашений наград канала одного пользователя.
/// <see cref="Success"/> ложно, если хотя бы одна награда не вернулась;
/// счётчики при этом содержат уже возвращённую часть.
/// </summary>
public sealed record UserRefundResult(bool Success, int RefundedCount, long RefundedPoints);
