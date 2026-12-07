using System.Text.RegularExpressions;

namespace MARS.TTS.Tests;

/// <summary>
/// Проверяет, что скрипт плеера возобновляет <c>AudioContext</c> после жеста
/// пользователя.
/// </summary>
/// <remarks>
/// <para>
/// Браузер создаёт <c>AudioContext</c> в состоянии <c>suspended</c> и не
/// выпускает звук до первого жеста. Сервер при этом исправно синтезирует и
/// рассылает аудио, поэтому поломка не видна ни в логах, ни в тестах хаба:
/// страница открывается, очередь наполняется, а в колонках тишина.
/// </para>
/// <para>
/// У RCL нет собственного JS-раннера (Vitest живёт только в
/// <c>MARS.ClientUi</c> и не собирает статику TTS), поэтому контракт скрипта
/// проверяется статически по исходнику, скопированному в выход тестов.
/// </para>
/// </remarks>
public class PlayerScriptTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly string[] GestureEvents = ["pointerdown", "keydown", "touchstart"];

    [Fact]
    public void Player_script_resumes_suspended_audio_context()
    {
        var script = ReadPlayerScript();

        var definition = Regex.Match(
            script,
            @"function\s+resumeAudioContext\s*\([^)]*\)\s*\{(?<body>[^}]*)\}",
            RegexOptions.CultureInvariant,
            RegexTimeout
        );

        Assert.True(
            definition.Success,
            "В player.js нет функции resumeAudioContext: AudioContext останется suspended."
        );

        var body = definition.Groups["body"].Value;

        Assert.True(
            Regex.IsMatch(
                body,
                @"\.state\s*===\s*[""']suspended[""']",
                RegexOptions.CultureInvariant,
                RegexTimeout
            ),
            "resumeAudioContext не проверяет state === \"suspended\"."
        );

        Assert.True(
            Regex.IsMatch(body, @"\.resume\s*\(", RegexOptions.CultureInvariant, RegexTimeout),
            "resumeAudioContext не вызывает audioContext.resume()."
        );
    }

    [Fact]
    public void Player_script_resumes_audio_context_on_first_user_gesture()
    {
        var script = ReadPlayerScript();

        var gestureList = Regex
            .Matches(
                script,
                @"\[(?<events>[^\[\]]*)\]",
                RegexOptions.CultureInvariant,
                RegexTimeout
            )
            .Select(match => match.Groups["events"].Value)
            .FirstOrDefault(events =>
                GestureEvents.All(eventName =>
                    Regex.IsMatch(
                        events,
                        $@"[""']{Regex.Escape(eventName)}[""']",
                        RegexOptions.CultureInvariant,
                        RegexTimeout
                    )
                )
            );

        Assert.False(
            string.IsNullOrEmpty(gestureList),
            "player.js не подписывает AudioContext на pointerdown, keydown и touchstart."
        );

        Assert.True(
            Regex.IsMatch(
                script,
                @"forEach\s*\([\s\S]{0,200}?addEventListener\s*\(\s*\w+\s*,\s*resumeAudioContext\s*\)",
                RegexOptions.CultureInvariant,
                RegexTimeout
            ),
            "Жесты перечислены, но на них не подписан resumeAudioContext."
        );
    }

    [Fact]
    public void Player_script_resumes_audio_context_before_decoding_audio()
    {
        var script = ReadPlayerScript();

        var resumeCall = script.IndexOf("resumeAudioContext();", StringComparison.Ordinal);
        var decode = script.IndexOf("decodeAudioData", StringComparison.Ordinal);

        Assert.True(
            resumeCall >= 0,
            "player.js не вызывает resumeAudioContext() перед воспроизведением."
        );
        Assert.True(decode >= 0, "player.js не декодирует аудио через decodeAudioData.");

        Assert.True(
            resumeCall < decode,
            "resumeAudioContext() вызывается после decodeAudioData: первое аудио уйдёт в тишину."
        );
    }

    private static string ReadPlayerScript() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Player", "player.js"));
}
