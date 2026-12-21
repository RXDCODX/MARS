using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Tests;

public class NetscapeCookieJarTests
{
    private const string CookieLine =
        ".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tcookie-value-1";

    [Fact]
    public void ParsesCommentsBlankLinesCrlfAndHttpOnly()
    {
        var content =
            "# Netscape HTTP Cookie File\r\n"
            + "\r\n"
            + "# comment\r\n"
            + "#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t1893456000\tHSID\tsecret-value\r\n"
            + "www.google.com\tFALSE\t/account\tFALSE\t0\tNID\tgoogle-value\r\n";

        var result = NetscapeCookieJar.ParseAndFilter(content, CookieProvider.YouTube);

        Assert.True(result.Success, result.Error);
        Assert.Equal(2, result.Cookies.Count);
        var httpOnly = Assert.Single(result.Cookies, cookie => cookie.Name == "HSID");
        Assert.True(httpOnly.HttpOnly);
        Assert.Equal(".youtube.com", httpOnly.Domain);
        Assert.Equal("secret-value", httpOnly.Value);
        Assert.Contains(result.Cookies, cookie => cookie.Name == "NID");
    }

    [Fact]
    public void FiltersForeignDomainsAndKeepsYouTubeAllowlist()
    {
        var content = string.Join(
            '\n',
            ".youtube.com\tTRUE\t/\tTRUE\t1\ta\t1",
            "example.com\tTRUE\t/\tTRUE\t1\tb\t2",
            "notyoutube.com\tTRUE\t/\tTRUE\t1\tc\t3",
            "youtube.com.evil.test\tTRUE\t/\tTRUE\t1\td\t4",
            "rr1---sn.googlevideo.com\tTRUE\t/\tFALSE\t1\te\t5",
            "accounts.google.com\tTRUE\t/\tTRUE\t1\tf\t6"
        );

        var result = NetscapeCookieJar.ParseAndFilter(content, CookieProvider.YouTube);

        Assert.True(result.Success, result.Error);
        Assert.Equal(
            [".youtube.com", "rr1---sn.googlevideo.com", "accounts.google.com"],
            result.Cookies.Select(cookie => cookie.Domain).ToArray()
        );
    }

    [Theory]
    [InlineData(".yandex.ru")]
    [InlineData("music.yandex.ru")]
    [InlineData("yandex.com")]
    [InlineData("yandex.net")]
    [InlineData("yandex.kz")]
    [InlineData("yandex.by")]
    [InlineData("yandex.ua")]
    public void YandexAllowlistAcceptsProviderDomains(string domain)
    {
        var content = $"{domain}\tTRUE\t/\tTRUE\t1\tSession_id\t1";

        var result = NetscapeCookieJar.ParseAndFilter(content, CookieProvider.YandexMusic);

        Assert.True(result.Success, result.Error);
        Assert.Single(result.Cookies);
    }

    [Fact]
    public void DeduplicatesByDomainPathNameLastWins()
    {
        var content = string.Join(
            '\n',
            ".youtube.com\tTRUE\t/\tTRUE\t1\tSID\told",
            ".youtube.com\tTRUE\t/\tTRUE\t2\tSID\tnew",
            "www.youtube.com\tTRUE\t/\tTRUE\t1\tSID\tother-domain"
        );

        var result = NetscapeCookieJar.ParseAndFilter(content, CookieProvider.YouTube);

        Assert.True(result.Success, result.Error);
        Assert.Equal(2, result.Cookies.Count);
        Assert.Equal("new", result.Cookies.Single(cookie => cookie.Domain == ".youtube.com").Value);
        Assert.Equal(
            2,
            result.Cookies.Single(cookie => cookie.Domain == ".youtube.com").ExpirationUnixSeconds
        );
    }

    [Fact]
    public void DeduplicatesLeadingDotVariants()
    {
        var content = string.Join(
            '\n',
            ".youtube.com\tTRUE\t/\tTRUE\t1\tSID\told",
            "youtube.com\tTRUE\t/\tTRUE\t2\tSID\tnew"
        );

        var result = NetscapeCookieJar.ParseAndFilter(content, CookieProvider.YouTube);

        Assert.True(result.Success, result.Error);
        var cookie = Assert.Single(result.Cookies);
        Assert.Equal("new", cookie.Value);
        Assert.Equal("youtube.com", cookie.Domain);
    }

    [Fact]
    public void RejectsIfNoRelevantCookiesRemain()
    {
        var result = NetscapeCookieJar.ParseAndFilter(
            "example.com\tTRUE\t/\tTRUE\t1\tSID\t1",
            CookieProvider.YouTube
        );

        Assert.False(result.Success);
        Assert.Contains("нет cookies", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("broken")]
    [InlineData(".youtube.com\tYES\t/\tTRUE\t1\tSID\t1")]
    [InlineData(".youtube.com\tTRUE\trelative\tTRUE\t1\tSID\t1")]
    [InlineData(".youtube.com\tTRUE\t/\tTRUE\t-1\tSID\t1")]
    [InlineData("bad domain\tTRUE\t/\tTRUE\t1\tSID\t1")]
    [InlineData(".youtube.com\tTRUE\t/\tTRUE\t1\t\t1")]
    [InlineData(".youtube.com\tTRUE\t/\tTRUE\t1\tSID\tbad\u0001value")]
    public void RejectsMalformedLineWithoutEchoingContent(string content)
    {
        var result = NetscapeCookieJar.ParseAndFilter(content, CookieProvider.YouTube);

        Assert.False(result.Success);
        Assert.DoesNotContain("SID", result.Error ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsTooManyLinesAndOversizedPayload()
    {
        var lines = new string[NetscapeCookieJarConstants.MaxLines + 1];
        Array.Fill(lines, "# comment");
        var tooManyLines = string.Join('\n', lines);

        var result = NetscapeCookieJar.ParseAndFilter(tooManyLines, CookieProvider.YouTube);
        Assert.False(result.Success);

        var oversized = new string('x', NetscapeCookieJarConstants.MaxUploadBytes + 1);
        var big = NetscapeCookieJar.ParseAndFilter(oversized, CookieProvider.YouTube);
        Assert.False(big.Success);
    }

    [Fact]
    public void RejectsTooManyRelevantCookies()
    {
        var lines = Enumerable
            .Range(0, NetscapeCookieJarConstants.MaxCookies + 1)
            .Select(index => $".youtube.com\tTRUE\t/\tTRUE\t1\tname{index}\tvalue{index}");
        var result = NetscapeCookieJar.ParseAndFilter(
            string.Join('\n', lines),
            CookieProvider.YouTube
        );

        Assert.False(result.Success);
        Assert.Contains("слишком много", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FormatPreservesHttpOnlyAndCanonicalFields()
    {
        var parsed = NetscapeCookieJar.ParseAndFilter(
            "#HttpOnly_.youtube.com\tTRUE\t/\tFALSE\t42\tSID\tsecret",
            CookieProvider.YouTube
        );

        var formatted = NetscapeCookieJar.Format(parsed.Cookies);

        Assert.Contains("# Netscape HTTP Cookie File", formatted);
        Assert.Contains("#HttpOnly_.youtube.com\tTRUE\t/\tFALSE\t42\tSID\tsecret\n", formatted);
    }

    [Fact]
    public void CombineJoinsProviderJarsAndSkipsCommentsDuplicatesHeader()
    {
        var youtube = NetscapeCookieJar.Format([
            new ParsedCookie(".youtube.com", true, true, "/", true, 1, "a", "1"),
        ]);
        var yandex = NetscapeCookieJar.Format([
            new ParsedCookie(".yandex.ru", false, true, "/", true, 2, "Session_id", "2"),
        ]);

        var combined = NetscapeCookieJar.Combine([youtube, yandex]);

        Assert.Contains(".youtube.com\tTRUE\t/\tTRUE\t1\ta\t1", combined);
        Assert.Contains(".yandex.ru\tTRUE\t/\tTRUE\t2\tSession_id\t2", combined);
        Assert.Equal(1, combined.Split("# Netscape HTTP Cookie File").Length - 1);
    }

    [Fact]
    public void DomainSummaryContainsOnlyDistinctHostsWithoutLeadingDot()
    {
        var parsed = NetscapeCookieJar.ParseAndFilter(
            string.Join(
                '\n',
                ".youtube.com\tTRUE\t/\tTRUE\t1\ta\t1",
                "www.youtube.com\tTRUE\t/\tTRUE\t1\tb\t2",
                "www.youtube.com\tTRUE\t/\tTRUE\t1\tc\t3"
            ),
            CookieProvider.YouTube
        );

        Assert.Equal(
            ["www.youtube.com", "youtube.com"],
            NetscapeCookieJar.GetDomainSummary(parsed.Cookies).ToArray()
        );
    }
}
