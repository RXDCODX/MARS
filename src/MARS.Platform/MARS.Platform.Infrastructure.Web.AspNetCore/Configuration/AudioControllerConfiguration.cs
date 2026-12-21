using static MARS.Shared.Constants.Platform.AudioControllerConfigurationConstants;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;

/// <summary>
/// Настройки подключения к MARS.AudioController — сервису управления громкостью
/// микрофона и микшером приложений. Работает на Windows-хосте, вне Docker.
/// </summary>
public class AudioControllerConfiguration
{
    /// <summary>
    /// Базовый адрес сервиса.
    /// </summary>
    public string BaseUrl { get; set; } = "http://localhost:30695";
}
