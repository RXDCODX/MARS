using System;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using MARS.Alerts.Application.TwitchMessages.TriggerWords;
using MARS.MediaStorage.Models;

namespace MARS.Alerts.Benchmarks;

[InProcess]
public class TriggerWordMatchBenchmark
{
    private IReadOnlyList<MediaInfo> _alerts = [];
    private string _message = string.Empty;

    [GlobalSetup]
    public void Setup()
    {
        var pool = new[]
        {
            "привет",
            "пока",
            "спасибо",
            "люди",
            "чат",
            "\"добрый вечер\"",
            "\"как дела\"",
            "\"спокойной ночи\"",
            "\"всем привет\"",
            "\"до встречи\"",
            "[a-z]+",
            "\\d+",
            "hello|hi",
            "foo.*bar",
            "x{2,4}",
            "(",
            "*bad",
            "[",
            "??",
            "\\",
            "^start",
            "end$",
            "^hello$",
            "начало",
            "конец",
            "звёзды",
            "люблю",
            "сегодня",
            "солнце",
            "дождь",
        };

        var rng = new Random(42);
        var alerts = new List<MediaInfo>(200);
        for (var i = 0; i < 200; i++)
        {
            var picks = Enumerable
                .Range(0, 3)
                .Select(_ => pool[rng.Next(pool.Length)])
                .Distinct()
                .ToArray();
            var trigger = string.Join(' ', picks);

            alerts.Add(
                new MediaInfo
                {
                    TextInfo = new MediaTextInfo { TriggerWord = trigger },
                    FileInfo = new MediaFileInfo
                    {
                        Type = MediaType.Image,
                        FilePath = "x",
                        FileName = "x",
                        Extension = ".png",
                    },
                    PositionInfo = new MediaPositionInfo(),
                    MetaInfo = new MediaMetaInfo { DisplayName = $"alert{i}", IsEnabled = true },
                    StylesInfo = new MediaStylesInfo(),
                }
            );
        }

        _alerts = alerts;
        _message =
            "всем привет в чате, добрый вечер как дела, сегодня солнце и дождь 12345 abcdef, начало и конец пути";
    }

    [Benchmark]
    public int Match() => TriggerWordMatcher.Match(_alerts, _message).Count;

    [Benchmark]
    public int MatchCold()
    {
        ClearCaches();
        return TriggerWordMatcher.Match(_alerts, _message).Count;
    }

    private static void ClearCaches()
    {
        var type = typeof(TriggerWordMatcher);
        foreach (var name in new[] { "TokenCache", "RegexCache" })
        {
            var field = type.GetField(
                name,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic
            );
            var dict = field?.GetValue(null);
            dict?.GetType().GetMethod("Clear")?.Invoke(dict, null);
        }
    }
}

public class Program
{
    public static void Main(string[] args) =>
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
