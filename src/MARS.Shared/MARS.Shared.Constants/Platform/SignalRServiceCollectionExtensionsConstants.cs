using MARS.Shared.Constants.Platform;

namespace MARS.Shared.Constants.Platform;

public static class SignalRServiceCollectionExtensionsConstants
{
    /// <summary>
    /// Потолок входящего сообщения.
    /// </summary>
    /// <remarks>
    /// У SignalR по умолчанию 32 КБ, а оверлей присылает крупные объекты: списки
    /// призов, пачки сообщений чата, конфигурацию раскладки. Стандартного потолка
    /// не хватало бы, и клиент получал бы ошибку про размер вместо работающего
    /// экрана.
    /// </remarks>
    public const int MaximumReceiveMessageSize = 256 * 1024;
}
