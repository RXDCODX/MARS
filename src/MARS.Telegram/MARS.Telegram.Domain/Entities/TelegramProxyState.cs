namespace MARS.Telegram.Domain.Entities;

/// <summary>
/// Прокси-адреса клиента WTelegram, заданные владельцем вручную. Одна строка на
/// сервис (<see cref="Id"/> = 1); пустая строка означает «не задано».
/// </summary>
public class TelegramProxyState
{
    public int Id { get; set; } = 1;

    public string ProxyUrl { get; set; } = string.Empty;

    public string MtProxyUrl { get; set; } = string.Empty;
}
