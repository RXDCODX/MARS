using MARS.Steam.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

/// <summary>Refresh token шифруется в базе и не читается из чужой строки.</summary>
public sealed class DataProtectionTokenProtectorTests
{
    [Fact]
    public void TokenRoundTripsThroughProtection()
    {
        var directory = Directory.CreateTempSubdirectory("mars-steam-dp-");

        try
        {
            var protector = CreateProtector(directory.FullName);

            var protectedToken = protector.Protect("refresh-token");

            Assert.NotEqual("refresh-token", protectedToken);
            Assert.Equal("refresh-token", protector.Unprotect(protectedToken));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void CorruptedTokenIsReportedAsMissing()
    {
        var directory = Directory.CreateTempSubdirectory("mars-steam-dp-");

        try
        {
            var protector = CreateProtector(directory.FullName);

            Assert.Null(protector.Unprotect("это не шифротекст"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static DataProtectionTokenProtector CreateProtector(string keyDirectory) =>
        new(
            DataProtectionProvider.Create(new DirectoryInfo(keyDirectory)),
            NullLogger<DataProtectionTokenProtector>.Instance
        );
}
