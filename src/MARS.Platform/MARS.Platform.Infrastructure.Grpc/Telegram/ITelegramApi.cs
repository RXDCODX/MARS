namespace MARS.Platform.Infrastructure.Grpc.Telegram;

public interface ITelegramApi
{
    ITelegramAdminApi Admin { get; }

    ITelegramMessagesApi Messages { get; }
}
