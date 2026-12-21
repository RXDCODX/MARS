using MARS.Shared.Constants.Platform;

namespace MARS.Shared.Constants.Platform;

public static class DevInfrastructureComposeConstants
{
    /// <summary>Команда.</summary>
    public const string Tool = "docker";

    /// <summary>Базовый compose-файл. Подключается dev-entrypoint'ом через include.</summary>
    /// <remarks>
    /// В командной строке его нет: <c>docker-compose.dev.yml</c> сам подключает базу,
    /// и второй <c>-f</c> дал бы двойное слияние. Константа остаётся, потому что по
    /// ней ищется корень репозитория и строится путь к базе для остальных читателей.
    /// </remarks>
    public const string ComposeFile = "docker-compose.yml";

    /// <summary>Dev-entrypoint: публикация хостовых портов, сборка и запуск сервисов, include базы.</summary>
    public const string DevComposeFile = "docker-compose.dev.yml";

    /// <summary>Файл окружения dev-стенда. Не создаётся и не правится кодом: там секреты владельца.</summary>
    public const string DevEnvironmentFile = ".env.development";

    /// <summary>Его шаблон — единственный источник ключей для сверки.</summary>
    public const string DevEnvironmentTemplateFile = ".env.development.example";
}
