/* eslint-disable unicorn/no-null -- проверяем контракт с null для пустого источника */
import { describe, expect, it } from "vitest";

import { resolveTrackPlatform } from "./trackPlatform";

describe("resolveTrackPlatform", () => {
  it("определяет платформу по videoId", () => {
    expect(
      resolveTrackPlatform({
        videoId: "soundcloud:293",
        url: "https://www.youtube.com/watch?v=MV_3Dpw-BRY",
      })
    ).toBe("soundcloud");
    expect(
      resolveTrackPlatform({
        videoId: "yandexmusic:456",
        url: "https://www.youtube.com/watch?v=MV_3Dpw-BRY",
      })
    ).toBe("yandexmusic");
    expect(
      resolveTrackPlatform({
        videoId: "MV_3Dpw-BRY",
        url: "https://soundcloud.com/forss/flickermood",
      })
    ).toBe("youtube");
  });

  it("принимает YouTube URL в videoId", () => {
    expect(
      resolveTrackPlatform({
        videoId: "https://youtu.be/MV_3Dpw-BRY",
        url: "https://soundcloud.com/forss/flickermood",
      })
    ).toBe("youtube");
  });

  it("для старых записей определяет платформу по url", () => {
    expect(
      resolveTrackPlatform({ url: "https://www.youtube.com/watch?v=abc" })
    ).toBe("youtube");
    expect(resolveTrackPlatform({ url: "https://youtu.be/MV_3Dpw-BRY" })).toBe(
      "youtube"
    );
    expect(
      resolveTrackPlatform({ url: "https://soundcloud.com/forss/flickermood" })
    ).toBe("soundcloud");
    expect(
      resolveTrackPlatform({ url: "https://m.soundcloud.com/artist/track" })
    ).toBe("soundcloud");
    expect(
      resolveTrackPlatform({
        url: "https://music.yandex.ru/album/123/track/456",
      })
    ).toBe("yandexmusic");
    expect(
      resolveTrackPlatform({
        url: "https://music.yandex.com/album/123/track/456",
      })
    ).toBe("yandexmusic");
  });

  it("не помечает YouTube без подтверждённого видео", () => {
    expect(
      resolveTrackPlatform({
        url: "https://www.youtube.com/channel/UC1234567890",
      })
    ).toBeNull();
    expect(
      resolveTrackPlatform({ url: "https://www.youtube.com/@handle" })
    ).toBeNull();
    expect(
      resolveTrackPlatform({ url: "https://www.youtube.com/watch" })
    ).toBeNull();
    expect(resolveTrackPlatform({ url: "https://youtube.com" })).toBeNull();
    expect(
      resolveTrackPlatform({
        url: "https://youtube-nocookie.com/embed/MV_3Dpw-BRY",
      })
    ).toBe("youtube");
    expect(
      resolveTrackPlatform({
        url: "https://www.youtube-nocookie.com/embed/MV_3Dpw-BRY",
      })
    ).toBe("youtube");
  });

  it("префиксы videoId не чувствительны к регистру", () => {
    expect(resolveTrackPlatform({ videoId: "SoundCloud:293" })).toBe(
      "soundcloud"
    );
    expect(resolveTrackPlatform({ videoId: "YANDEXMUSIC:456" })).toBe(
      "yandexmusic"
    );
    expect(resolveTrackPlatform({ videoId: "SPOTIFY:4uLU6hMCjMI75M1A2tKUQC" })).toBe(
      "spotify"
    );
  });

  it("не принимает поддельные хосты Яндекс.Музыки", () => {
    expect(
      resolveTrackPlatform({
        url: "https://music.yandex.evil.com/album/123/track/456",
      })
    ).toBeNull();
  });

  it("неизвестный источник и пустые данные дают null", () => {
    expect(resolveTrackPlatform(undefined)).toBeNull();
    expect(resolveTrackPlatform(null)).toBeNull();
    expect(resolveTrackPlatform({})).toBeNull();
    expect(
      resolveTrackPlatform({
        videoId: "video-1",
        url: "https://example.test/track",
      })
    ).toBeNull();
  });

  it("определяет Spotify по videoId и ссылке на трек", () => {
    expect(resolveTrackPlatform({ videoId: "spotify:4uLU6hMCjMI75M1A2tKUQC" })).toBe(
      "spotify"
    );
    expect(
      resolveTrackPlatform({
        url: "https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC?si=abc",
      })
    ).toBe("spotify");
    expect(
      resolveTrackPlatform({
        url: "https://open.spotify.com/intl-ru/track/4uLU6hMCjMI75M1A2tKUQC",
      })
    ).toBe("spotify");
    expect(
      resolveTrackPlatform({
        url: "https://open.spotify.com/album/1ATL5GLyefJaxhQzSPVrLX",
      })
    ).toBeNull();
    expect(
      resolveTrackPlatform({
        url: "https://open.spotify.com/album/1ATL5GLyefJaxhQzSPVrLX/track/4uLU6hMCjMI75M1A2tKUQC",
      })
    ).toBeNull();
    expect(
      resolveTrackPlatform({
        url: "https://evil.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC",
      })
    ).toBeNull();
  });

  it("невалидный videoId не мешает fallback по url", () => {
    expect(
      resolveTrackPlatform({
        videoId: "video-1",
        url: "https://www.youtube.com/watch?v=MV_3Dpw-BRY",
      })
    ).toBe("youtube");
  });
});
