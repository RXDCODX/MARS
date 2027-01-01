/* eslint-disable unicorn/no-null -- null в контракте browserTrack */
import { act, renderHook } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import type { BrowserTrackInfo } from "@/shared/api";

import {
  BROWSER_TRACK_BADGE_LABEL,
  browserTrackToBaseTrackInfo,
  buildBrowserTrackViewModel,
  computeBrowserTrackElapsedSeconds,
  formatBrowserTrackPlatformLabel,
  hasValidBrowserTrackDuration,
  useBrowserTrackViewModel,
} from "./browserTrack";

const NOW = Date.parse("2026-01-01T12:00:10.000Z");

const makeTrack = (
  overrides: Partial<BrowserTrackInfo> = {}
): BrowserTrackInfo => ({
  source: "youtube",
  title: "Browser Song",
  artist: "Browser Artist",
  album: "Browser Album",
  artworkUrl: "https://example.test/art.jpg",
  url: "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
  durationSeconds: 200,
  positionSeconds: 30,
  reportedAtUtc: "2026-01-01T12:00:00.000Z",
  ...overrides,
});

describe("browserTrack helpers", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("переводит source в читаемое название платформы", () => {
    expect(formatBrowserTrackPlatformLabel("youtube")).toBe("YouTube");
    expect(formatBrowserTrackPlatformLabel("yandex-music")).toBe(
      "Яндекс.Музыка"
    );
    expect(formatBrowserTrackPlatformLabel("soundcloud")).toBe("SoundCloud");
    expect(formatBrowserTrackPlatformLabel("unknown")).toBe("unknown");
  });

  it("собирает view-модель с бейджем, артистом, альбомом и обложкой", () => {
    const view = buildBrowserTrackViewModel(makeTrack(), NOW);

    expect(view.badgeLabel).toBe(BROWSER_TRACK_BADGE_LABEL);
    expect(view.badgeLabel).toBe("Браузер");
    expect(view.platformLabel).toBe("YouTube");
    expect(view.title).toBe("Browser Song");
    expect(view.artist).toBe("Browser Artist");
    expect(view.artistLabel).toBe("Browser Artist");
    expect(view.album).toBe("Browser Album");
    expect(view.subtitle).toBe("Browser Artist · Browser Album");
    expect(view.artworkUrl).toBe("https://example.test/art.jpg");
    expect(view.url).toBe("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
    expect(view.hasDuration).toBe(true);
    expect(view.durationLabel).toBe("3:20");
    expect(view.isPlaying).toBe(true);
  });

  it("экстраполирует позицию от reportedAtUtc и ограничивает длительностью", () => {
    const fresh = buildBrowserTrackViewModel(makeTrack(), NOW);
    expect(fresh.elapsedSeconds).toBeCloseTo(40, 5);
    expect(fresh.elapsedLabel).toBe("0:40");
    expect(fresh.progressRatio).toBeCloseTo(40 / 200, 5);

    const overdue = buildBrowserTrackViewModel(
      makeTrack({ positionSeconds: 190 }),
      NOW
    );
    expect(overdue.elapsedSeconds).toBe(200);
    expect(overdue.progressRatio).toBe(1);
  });

  it("не уходит в минус и игнорирует некорректное reportedAtUtc", () => {
    expect(
      computeBrowserTrackElapsedSeconds(
        {
          positionSeconds: -10,
          durationSeconds: 100,
          reportedAtUtc: "2026-01-01T12:00:00.000Z",
        },
        NOW
      )
    ).toBe(0);

    expect(
      computeBrowserTrackElapsedSeconds(
        {
          positionSeconds: 15,
          durationSeconds: 100,
          reportedAtUtc: "not-a-date",
        },
        NOW
      )
    ).toBe(15);

    // Отчёт из будущего не должен откатывать позицию назад.
    expect(
      computeBrowserTrackElapsedSeconds(
        {
          positionSeconds: 15,
          durationSeconds: 100,
          reportedAtUtc: "2026-01-01T12:01:00.000Z",
        },
        NOW
      )
    ).toBe(15);
  });

  it("без валидной длительности показывает позицию без прогресса и процентов", () => {
    for (const durationSeconds of [undefined, 0, -5, NaN]) {
      expect(hasValidBrowserTrackDuration(durationSeconds)).toBe(false);
      const view = buildBrowserTrackViewModel(
        makeTrack({ durationSeconds, positionSeconds: 12 }),
        NOW
      );

      expect(view.hasDuration).toBe(false);
      expect(view.durationSeconds).toBeNull();
      expect(view.durationLabel).toBe("—");
      expect(view.progressRatio).toBe(0);
      expect(view.elapsedSeconds).toBeCloseTo(22, 5);
      expect(view.elapsedLabel).toBe("0:22");
      expect(view.timeLabel).toBe("0:22");
    }
  });

  it("null-трек не превращается во view-модель, а hook не запускает интервал", () => {
    vi.useFakeTimers();
    const intervalSpy = vi.spyOn(globalThis, "setInterval");
    const { result, rerender } = renderHook(
      ({ track }: { track: BrowserTrackInfo | null }) =>
        useBrowserTrackViewModel(track),
      { initialProps: { track: null } }
    );

    expect(result.current).toBeNull();
    expect(intervalSpy).not.toHaveBeenCalled();

    rerender({ track: null });
    expect(result.current).toBeNull();
  });

  it("hook обновляет позицию по таймеру, пока трек видим", () => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date(NOW));
    const source = makeTrack({ reportedAtUtc: "2026-01-01T12:00:00.000Z" });

    const { result, unmount } = renderHook(() =>
      useBrowserTrackViewModel(source, 250)
    );

    expect(result.current?.elapsedSeconds).toBeCloseTo(40, 5);

    act(() => {
      vi.advanceTimersByTime(1000);
    });

    expect(result.current?.elapsedSeconds).toBeCloseTo(41, 5);
    unmount();
  });

  it("конвертирует browserTrack в BaseTrackInfo для существующих компонентов", () => {
    const source = makeTrack({ artist: undefined, durationSeconds: undefined });
    const view = buildBrowserTrackViewModel(source, NOW);
    const base = browserTrackToBaseTrackInfo(source, view);

    expect(base.id).toBe(view.id);
    expect(base.trackName).toBe("Browser Song");
    expect(base.title).toBe("Browser Song");
    expect(base.authors).toEqual([]);
    expect(base.duration).toBe("");
    expect(base.url).toBe(source.url);
    expect(base.artworkUrl).toBe(source.artworkUrl);
    expect(base.cacheStatus).toBe("browser");
  });

  it("подставляет заглушку вместо пустого артиста", () => {
    const view = buildBrowserTrackViewModel(
      makeTrack({ artist: "  ", album: undefined, title: "" }),
      NOW
    );

    expect(view.artist).toBeNull();
    expect(view.artistLabel).toBe("Неизвестный исполнитель");
    expect(view.subtitle).toBe("Неизвестный исполнитель");
    expect(view.title).toBe("Без названия");
  });
});
