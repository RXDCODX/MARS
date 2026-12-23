using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.Services;
using MARS.Telegram.Infrastructure.MTProto.WTelegram;
using MARS.TestKit;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using WTelegramClient = WTelegram.Client;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Клиент WTelegram в автономном микросервисе.
/// </summary>
/// <remarks>
/// Вход и повторы принадлежат <c>TelegramConnectionOwner</c>; здесь проверяется
/// обвязка службы: статус, приём кода, ожидание подключения и передача ошибки
/// входа вызывающему.
/// </remarks>
public class WTelegramClientServiceTests
{
    /// <summary>Настоящий api_hash: 32 hex-символа, из него выводится ключ сессии.</summary>
    private const string ApiHash = "0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task FreshServiceIsNotAuthenticated()
    {
        var status = await Create(Mock.Of<IWTelegramClientFactory>()).GetClientStatusAsync(Token);

        Assert.False(status.IsAuthenticated);
        Assert.False(status.IsAwaitingCode);
    }

    /// <summary>
    /// Пока Telegram не подключён, GetClientAsync не возвращает клиента: сервис
    /// простаивает и ждёт, а остановка службы отменяет ожидание.
    /// </summary>
    [Fact]
    public async Task Клиент_Не_Выдаётся_Пока_Нет_Подключения()
    {
        var factory = new Mock<IWTelegramClientFactory>();
        factory
            .Setup(item => item.LoginAsUserAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("прокси недоступен"));
        var service = Create(factory.Object);

        await service.StartAsync(Token);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
            timeout.CancelAfter(TimeSpan.FromMilliseconds(200));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                service.GetClientAsync(timeout.Token)
            );
        }
        finally
        {
            await service.StopAsync(Token);
        }
    }

    /// <summary>
    /// Переавторизация делает новую попытку входа и не оставляет в статусе
    /// авторизованного клиента: <c>User</c> у невошедшего клиента пуст.
    /// </summary>
    [Fact]
    public async Task Переподключение_Входит_Заново()
    {
        var factory = new Mock<IWTelegramClientFactory>();
        factory
            .Setup(item => item.LoginAsUserAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewClient());
        var service = Create(factory.Object);

        await service.StartAsync(Token);

        try
        {
            await service.ReLoginAsync(Token);

            var status = await service.GetClientStatusAsync(Token);

            Assert.False(status.IsAuthenticated);
            factory.Verify(
                item => item.LoginAsUserAsync(It.IsAny<CancellationToken>()),
                Times.AtLeastOnce
            );
        }
        finally
        {
            await service.StopAsync(Token);
        }
    }

    /// <summary>
    /// Ввод кода подтверждения работает: код приходит с веб-страницы «WTelegram
    /// Клиент», и раньше сервис отказывал всегда — код было некуда вводить, а
    /// первый вход пользовательского аккаунта был невозможен. Куда код уходит и
    /// что бывает при пустом значении, проверяет
    /// <c>WTelegramVerificationCodeTests</c>.
    /// </summary>
    [Fact]
    public void VerificationCodeIsAccepted()
    {
        Assert.True(Create(Mock.Of<IWTelegramClientFactory>()).SubmitVerificationCode("12345"));
    }

    /// <summary>
    /// Без учётных данных приложения клиент не создаётся: подключаться нечем, и
    /// внятная ошибка с именем ключа лучше молчаливого таймаута. Ошибка уходит
    /// вызывающему переавторизацию, а не глотается в лог.
    /// </summary>
    [Fact]
    public async Task MissingCredentialsAreReported()
    {
        var factory = new WTelegramClientFactory(
            new MutableOptionsMonitor<TelegramConfiguration>(new TelegramConfiguration()),
            new ChatTestDbContextFactory(),
            NullLogger<WTelegramClientFactory>.Instance
        );
        var service = Create(factory);

        await service.StartAsync(Token);

        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ReLoginAsync(Token)
            );

            Assert.Contains("Telegram__ApiId", error.Message);
        }
        finally
        {
            await service.StopAsync(Token);
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    /// Клиент без входа: конструктор обращается только к конфигурации приложения и
    /// создаёт пустой поток сессии, сети на нём нет.
    /// </summary>
    private static WTelegramClient NewClient() =>
        new(
            key =>
                key switch
                {
                    "api_id" => "1234567",
                    "api_hash" => ApiHash,
                    _ => null,
                },
            new MemoryStream()
        );

    private static WTelegramClientService Create(IWTelegramClientFactory factory) =>
        new(
            factory,
            NullLoggerFactory.Instance,
            NullLogger<WTelegramClientService>.Instance,
            Options.Create(new TelegramConnectionOptions()),
            TimeProvider.System
        );
}
