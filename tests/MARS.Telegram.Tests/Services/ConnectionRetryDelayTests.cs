using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.Services;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Пауза между повторными входами: экспонента с потолком и разбросом.
/// </summary>
public class ConnectionRetryDelayTests
{
    [Fact]
    public void Первая_Пауза_Равна_Начальной()
    {
        var options = new TelegramConnectionOptions
        {
            InitialDelaySeconds = 5,
            MaxDelaySeconds = 300,
        };

        Assert.Equal(TimeSpan.FromSeconds(4), ConnectionRetryDelay.Compute(0, options, 0));
        Assert.Equal(TimeSpan.FromSeconds(5), ConnectionRetryDelay.Compute(0, options, 0.5));
        Assert.Equal(TimeSpan.FromSeconds(6), ConnectionRetryDelay.Compute(0, options, 1));
    }

    [Fact]
    public void Пауза_Удваивается_С_Каждой_Неудачей()
    {
        var options = new TelegramConnectionOptions
        {
            InitialDelaySeconds = 5,
            MaxDelaySeconds = 300,
        };

        Assert.Equal(TimeSpan.FromSeconds(20), ConnectionRetryDelay.Compute(2, options, 0.5));
    }

    [Fact]
    public void Пауза_Не_Превышает_Потолок()
    {
        var options = new TelegramConnectionOptions
        {
            InitialDelaySeconds = 5,
            MaxDelaySeconds = 300,
        };

        var delay = ConnectionRetryDelay.Compute(20, options, 1);

        Assert.InRange(delay, TimeSpan.FromSeconds(300), TimeSpan.FromSeconds(360));
    }

    [Fact]
    public void Нулевая_Начальная_Пауза_Не_Даёт_Ноль()
    {
        var options = new TelegramConnectionOptions
        {
            InitialDelaySeconds = 0,
            MaxDelaySeconds = 0,
        };

        var delay = ConnectionRetryDelay.Compute(0, options, 0.5);

        Assert.Equal(TimeSpan.FromSeconds(1), delay);
    }
}
