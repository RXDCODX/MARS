using static MARS.Shared.Constants.Shikimori.ShikimoriSettingsConstants;

namespace MARS.Shikimori.Application.Configuration;

/// <summary>Настройки приложения, используемые при формировании ссылок Shikimori.</summary>
public sealed class ShikimoriSettings
{
    public string ShikimoriSite { get; set; } = "https://shikimori.one";
}
