using MARS.Telegram.Application.PyroAlerts;
using MARS.Telegram.Domain.Entities;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Формы идентификатора чата: конфигурация и Bot API используют <c>-100…</c>,
/// MTProto присылает native id.
/// </summary>
public sealed class PyroAlertsChatIdTests
{
    [Theory]
    [InlineData(-1001234567890L, 1234567890L)]
    [InlineData(-123456789L, 123456789L)]
    [InlineData(123456789L, 123456789L)]
    public void ConvertsBotApiIdToNative(long configured, long expected)
    {
        Assert.Equal(expected, PyroAlertsChatId.ToNative(configured));
    }

    [Fact]
    public void MatchesOnlyConfiguredChat()
    {
        Assert.True(PyroAlertsChatId.Matches(-1001234567890L, 1234567890L));
        Assert.False(PyroAlertsChatId.Matches(-1001234567890L, 1234567891L));
        Assert.False(PyroAlertsChatId.Matches(null, 1234567890L));
    }

    [Theory]
    [InlineData(1234567890L, TelegramPeerKind.Channel, -1001234567890L)]
    [InlineData(100500L, TelegramPeerKind.Chat, -100500L)]
    [InlineData(402763435L, TelegramPeerKind.User, 402763435L)]
    public void ConvertsNativeIdToBotApiForm(long nativeId, TelegramPeerKind kind, long expected)
    {
        Assert.Equal(expected, PyroAlertsChatId.ToBotApi(nativeId, kind));
    }

    [Theory]
    [InlineData(1234567890L, TelegramPeerKind.Channel)]
    [InlineData(100500L, TelegramPeerKind.Chat)]
    [InlineData(402763435L, TelegramPeerKind.User)]
    public void BotApiFormRoundTripsBackToNative(long nativeId, TelegramPeerKind kind)
    {
        Assert.Equal(
            nativeId,
            PyroAlertsChatId.ToNative(PyroAlertsChatId.ToBotApi(nativeId, kind))
        );
    }
}
