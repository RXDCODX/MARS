using MARS.Shared.Constants.Platform;

namespace MARS.Shared.Constants.Platform;

public static class DevPrometheusTargetRegistrarConstants
{
    /// <summary>Каталог целей относительно корня репозитория.</summary>
    /// <remarks>
    /// Тот же путь смонтирован в контейнер Prometheus только dev-оверрайдом: в
    /// боевом стенде хостовые процессы не появляются, а каталог был бы лишним.
    /// </remarks>
    public const string TargetsDirectory = "data/prometheus-local";

    /// <summary>Адрес хоста из контейнера: на Windows и macOS он есть сам.</summary>
    /// <remarks>
    /// На Linux имя даёт <c>extra_hosts: host.docker.internal:host-gateway</c> у
    /// контейнера Prometheus — тем же приёмом, что и AudioController ходит к
    /// микшеру Windows.
    /// </remarks>
    public const string HostAddress = "host.docker.internal";

    /// <summary>Ключ конфигурации с портом, который сервис объявляет целью.</summary>
    /// <remarks>
    /// Задаёт генератор профиля (<c>scripts/local_launch.py</c>) из строки
    /// <c>port=</c> файла данных. Второго источника правды не появляется: порт
    /// профиля и порт цели обязаны совпадать, иначе Prometheus опросил бы не тот
    /// адрес.
    /// </remarks>
    public const string MetricsPortKey = "Dev:MetricsPort";
}
