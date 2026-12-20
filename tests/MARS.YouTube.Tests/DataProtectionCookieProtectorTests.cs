using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class DataProtectionCookieProtectorTests
{
    [Fact]
    public void RoundTripsWithDistinctProviderPurposes()
    {
        var protector = new DataProtectionCookieProtector(
            new EphemeralDataProtectionProvider(),
            NullLogger<DataProtectionCookieProtector>.Instance
        );

        var protectedValue = protector.Protect(CookieProvider.YouTube, "Netscape cookie content");

        Assert.NotEqual("Netscape cookie content", protectedValue);
        Assert.Equal(
            "Netscape cookie content",
            protector.Unprotect(CookieProvider.YouTube, protectedValue)
        );
        Assert.Null(protector.Unprotect(CookieProvider.YandexMusic, protectedValue));
    }

    [Fact]
    public void CorruptPayloadReturnsNullWithoutThrowing()
    {
        var protector = new DataProtectionCookieProtector(
            new EphemeralDataProtectionProvider(),
            NullLogger<DataProtectionCookieProtector>.Instance
        );

        Assert.Null(protector.Unprotect(CookieProvider.YouTube, "not-a-protected-value"));
    }

    [Fact]
    public void KeysFromAnotherProviderCannotDecrypt()
    {
        var directoryA = Directory.CreateTempSubdirectory("mars-youtube-dp-a-");
        var directoryB = Directory.CreateTempSubdirectory("mars-youtube-dp-b-");

        try
        {
            var protectorA = new DataProtectionCookieProtector(
                DataProtectionProvider.Create(directoryA),
                NullLogger<DataProtectionCookieProtector>.Instance
            );
            var protectorB = new DataProtectionCookieProtector(
                DataProtectionProvider.Create(directoryB),
                NullLogger<DataProtectionCookieProtector>.Instance
            );

            var protectedValue = protectorA.Protect(CookieProvider.YouTube, "payload");

            Assert.Null(protectorB.Unprotect(CookieProvider.YouTube, protectedValue));
        }
        finally
        {
            directoryA.Delete(recursive: true);
            directoryB.Delete(recursive: true);
        }
    }
}
