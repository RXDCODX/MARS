import { describe, expect, it } from "vitest";

import {
  buildPlayerKey,
  getPlayerWaitingLabel,
  isWaitingForCache,
  resolvePlayerSource,
} from "./playerSource";

/**
 * Выбор источника для ReactPlayer.
 *
 * Раньше оверлей всегда играл `track.url`, то есть YouTube-ссылку. Пока
 * медиакеш не готов, источник не отдаётся вовсе — иначе ReactPlayer снова
 * начинает грузить YouTube-страницу вместо файла из кеша.
 */
describe("источник плеера SoundRequest", () => {
  const url = "https://www.youtube.com/watch?v=MV_3Dpw-BRY";
  const mediaUrl = "https://media-storage.local/media/abc123.mp4";

  it("предпочитает mediaUrl из медиакеша", () => {
    const track = { url, mediaUrl, cacheStatus: "ready" as const };

    expect(resolvePlayerSource(track)).toBe(mediaUrl);
    expect(isWaitingForCache(track)).toBe(false);
  });

  it("без полей кеша играет прежний url", () => {
    expect(resolvePlayerSource({ url })).toBe(url);
    expect(isWaitingForCache({ url })).toBe(false);
  });

  it("YouTube-трек из старой БД без mediaUrl ждёт, а не играет iframe", () => {
    const track = { url, videoId: "MV_3Dpw-BRY", cacheStatus: "none" as const };

    expect(resolvePlayerSource(track)).toBeUndefined();
    expect(isWaitingForCache(track)).toBe(true);
  });

  it("Spotify и SoundCloud без videoId играют url даже при cacheStatus none", () => {
    const spotify = {
      url: "https://open.spotify.com/track/abc",
      cacheStatus: "none" as const,
    };
    const soundCloud = {
      url: "https://soundcloud.com/artist/track",
      cacheStatus: "none" as const,
    };

    expect(resolvePlayerSource(spotify)).toBe(spotify.url);
    expect(isWaitingForCache(spotify)).toBe(false);
    expect(resolvePlayerSource(soundCloud)).toBe(soundCloud.url);
    expect(isWaitingForCache(soundCloud)).toBe(false);
  });

  it("не отдаёт url, пока кеш не готов", () => {
    const track = { url, cacheStatus: "downloading" as const };

    expect(resolvePlayerSource(track)).toBeUndefined();
    expect(isWaitingForCache(track)).toBe(true);
    expect(getPlayerWaitingLabel(track.cacheStatus)).toBe("Готовится…");
  });

  it("не отдаёт url, если кеш помечен ready без mediaUrl", () => {
    expect(resolvePlayerSource({ url, cacheStatus: "ready" })).toBeUndefined();
    expect(isWaitingForCache({ url, cacheStatus: "ready" })).toBe(true);
  });

  it("играет url для трека вне YouTube-кеша", () => {
    const spotify = {
      url: "https://open.spotify.com/track/abc",
      cacheStatus: "none" as const,
    };

    expect(resolvePlayerSource(spotify)).toBe(spotify.url);
    expect(isWaitingForCache(spotify)).toBe(false);
  });

  it("показывает отдельный текст для сбоя кеша", () => {
    expect(getPlayerWaitingLabel("failed")).toBe("Не удалось подготовить трек");
  });

  it("меняет ключ, когда появляется mediaUrl", () => {
    const pending = buildPlayerKey("queue-1", {
      url,
      cacheStatus: "downloading",
    });
    const ready = buildPlayerKey("queue-1", {
      url,
      mediaUrl,
      cacheStatus: "ready",
    });

    expect(pending).not.toBe(ready);
    expect(ready).toContain(mediaUrl);
  });
});
