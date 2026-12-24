import { describe, expect, it } from "vitest";

import {
  buildPlayerKey,
  getPlayerWaitingLabel,
  isAudioOnlyVideoTrack,
  isExternalAudioTrack,
  isWaitingForCache,
  resolvePlayerSource,
} from "./playerSource";

/**
 * Выбор источника для медиаплеера.
 *
 * Раньше оверлей всегда играл `track.url`, то есть YouTube-ссылку. Пока
 * медиакеш не готов, источник не отдаётся вовсе — иначе плеер снова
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

  it("SoundCloud без videoId играет url даже при cacheStatus none", () => {
    const soundCloud = {
      url: "https://soundcloud.com/artist/track",
      cacheStatus: "none" as const,
    };

    expect(resolvePlayerSource(soundCloud)).toBe(soundCloud.url);
    expect(isWaitingForCache(soundCloud)).toBe(false);
  });

  it("SoundCloud с videoId ждёт mediaUrl и не отдаёт страницу SoundCloud", () => {
    const pending = {
      url: "https://soundcloud.com/forss/flickermood",
      videoId: "soundcloud:293",
      cacheStatus: "queued" as const,
    };

    expect(isExternalAudioTrack(pending)).toBe(true);
    expect(resolvePlayerSource(pending)).toBeUndefined();
    expect(isWaitingForCache(pending)).toBe(true);

    const ready = {
      ...pending,
      mediaUrl: "/api/SoundRequest/cache/sc-293/audio.m4a",
      cacheStatus: "ready" as const,
    };
    expect(resolvePlayerSource(ready)).toBe(ready.mediaUrl);
    expect(isWaitingForCache(ready)).toBe(false);
  });

  it("Яндекс.Музыка с videoId ждёт mediaUrl и не отдаёт страницу Яндекса", () => {
    const pending = {
      url: "https://music.yandex.ru/album/123/track/456",
      videoId: "yandexmusic:456",
      cacheStatus: "queued" as const,
    };

    expect(isExternalAudioTrack(pending)).toBe(true);
    expect(resolvePlayerSource(pending)).toBeUndefined();
    expect(isWaitingForCache(pending)).toBe(true);
    expect(
      resolvePlayerSource({ ...pending, cacheStatus: "none" })
    ).toBeUndefined();
    expect(isWaitingForCache({ ...pending, cacheStatus: "none" })).toBe(true);

    const ready = {
      ...pending,
      mediaUrl: "/api/SoundRequest/cache/ym-456/audio.mp3",
      cacheStatus: "ready" as const,
    };
    expect(resolvePlayerSource(ready)).toBe(ready.mediaUrl);
    expect(isWaitingForCache(ready)).toBe(false);
  });

  it("Spotify с videoId ждёт mediaUrl и не отдаёт ссылку на YouTube-страницу", () => {
    const pending = {
      url: "https://www.youtube.com/watch?v=MV_3Dpw-BRY",
      videoId: "spotify:4uLU6hMCjMI75M1A2tKUQC",
      cacheStatus: "queued" as const,
    };

    expect(isExternalAudioTrack(pending)).toBe(true);
    expect(isExternalAudioTrack({ ...pending, mediaKind: "video" })).toBe(
      false
    );
    expect(resolvePlayerSource(pending)).toBeUndefined();
    expect(isWaitingForCache(pending)).toBe(true);

    const ready = {
      ...pending,
      mediaUrl: "/api/SoundRequest/cache/sp-4uLU6hMCjMI75M1A2tKUQC/audio.m4a",
      cacheStatus: "ready" as const,
    };
    expect(resolvePlayerSource(ready)).toBe(ready.mediaUrl);
    expect(isWaitingForCache(ready)).toBe(false);

    const videoTrack = {
      ...pending,
      mediaUrl: "/api/SoundRequest/cache/MV_3Dpw-BRY/video.mp4",
      mediaKind: "video" as const,
      cacheStatus: "ready" as const,
    };
    expect(isExternalAudioTrack(videoTrack)).toBe(false);
    expect(isAudioOnlyVideoTrack(videoTrack)).toBe(false);
    expect(resolvePlayerSource(videoTrack)).toBe(videoTrack.mediaUrl);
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
    const soundCloud = {
      url: "https://soundcloud.com/artist/track",
      cacheStatus: "none" as const,
    };

    expect(resolvePlayerSource(soundCloud)).toBe(soundCloud.url);
    expect(isWaitingForCache(soundCloud)).toBe(false);
  });

  it("распознаёт YouTube-трек с аудио-кешем как аудио-только", () => {
    const audioOnly = {
      url,
      videoId: "i9lYwVm1NDg",
      mediaKind: "audio" as const,
    };

    expect(isAudioOnlyVideoTrack(audioOnly)).toBe(true);
    expect(isAudioOnlyVideoTrack({ ...audioOnly, mediaKind: "video" })).toBe(
      false
    );
    expect(isAudioOnlyVideoTrack({ url, videoId: "i9lYwVm1NDg" })).toBe(false);
  });

  it("не считает внешний аудио-трек YouTube-треком с аудио-кешем", () => {
    for (const videoId of [
      "soundcloud:293",
      "yandexmusic:456",
      "spotify:4uLU6hMCjMI75M1A2tKUQC",
    ]) {
      expect(
        isAudioOnlyVideoTrack({
          url: "https://example.test/track",
          videoId,
          mediaKind: "audio",
        })
      ).toBe(false);
    }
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
