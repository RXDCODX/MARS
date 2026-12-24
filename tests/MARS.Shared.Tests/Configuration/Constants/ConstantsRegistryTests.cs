using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Platform;

namespace MARS.Shared.Tests.Configuration.Constants;

/// <summary>
/// Реестр — единственная связь ключа .constants с путём конфигурации; его
/// расхождение с файлом означало бы константу, которую сервис не видит.
/// </summary>
public class ConstantsRegistryTests
{
    [Fact]
    public void EveryRegistryKeyExistsInConstantsFile()
    {
        var content = ConstantsFile.Read(FindConstantsFile());
        var keys = content.Values.Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);

        Assert.All(ConstantsRegistry.All, descriptor => Assert.Contains(descriptor.Key, keys));
    }

    [Fact]
    public void KeysWithoutConfigurationPathAreNotRegistered()
    {
        Assert.Null(ConstantsRegistry.Find("POSTGRES_USER"));
        Assert.Null(ConstantsRegistry.Find("POSTGRES_DB"));
        Assert.Null(ConstantsRegistry.Find("MARS_DISCORD_TTS_RELAY_GUILD_ID"));
        Assert.Null(ConstantsRegistry.Find("MARS_DISCORD_TTS_RELAY_VOICE_CHANNEL_ID"));
    }

    [Fact]
    public void KeysAndPathsAreUnique()
    {
        Assert.Equal(
            ConstantsRegistry.All.Count,
            ConstantsRegistry.All.Select(descriptor => descriptor.Key).Distinct().Count()
        );
        Assert.Equal(
            ConstantsRegistry.All.Count,
            ConstantsRegistry
                .All.Select(descriptor => descriptor.ConfigurationPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count()
        );
    }

    [Theory]
    [InlineData("SHIKIMORI_SITE", "Shikimori:ShikimoriSite")]
    [InlineData("AUDIO_CONTROLLER_URL", "AudioController:BaseUrl")]
    [InlineData("MEDIA_GIT_ENABLED", "MediaGit:Enabled")]
    [InlineData("MEDIA_STORAGE__MAXUPLOAD_SIZEMB", "MediaStorage:MaxUploadSizeMb")]
    [InlineData("RABBITMQ_USER", "RabbitMq:UserName")]
    public void KnownKeyMapsToConfigurationPath(string key, string path)
    {
        Assert.Equal(path, ConstantsRegistry.Find(key)?.ConfigurationPath);
    }

    private static string FindConstantsFile()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, ".constants");

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Файл .constants не найден выше каталога тестов.");
    }
}
