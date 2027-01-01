/* eslint-disable unicorn/no-null -- null в контракте browserTrack */
import "@testing-library/jest-dom/vitest";

import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { type BrowserTrackInfo, PlayerStateVideoStateEnum } from "@/shared/api";
import {
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import { StreamOverlay } from "./StreamOverlay";
import { seedOverlayStore } from "./variants/__fixtures__/seedOverlayStore";
import { OVERLAY_ORDER, OVERLAY_REGISTRY } from "./variants/registry";
import { StreamOverlayHost } from "./variants/StreamOverlayHost";
import type { StreamOverlayVariantId } from "./variants/types";
import { OVERLAY_STORAGE_KEY } from "./variants/useSelectedOverlay";

const browserTrack = (
  overrides: Partial<BrowserTrackInfo> = {}
): BrowserTrackInfo => ({
  source: "youtube",
  title: "Browser Song",
  artist: "Browser Artist",
  album: "Browser Album",
  artworkUrl: "https://example.test/browser-art.jpg",
  url: "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
  durationSeconds: 200,
  positionSeconds: 30,
  reportedAtUtc: new Date(Date.now() - 5000).toISOString(),
  ...overrides,
});

const selectVariant = (variantId: StreamOverlayVariantId) => {
  localStorage.setItem(OVERLAY_STORAGE_KEY, variantId);
};

describe("StreamOverlay: трек браузера", () => {
  let transport: RootStateTransport;

  beforeEach(() => {
    transport = installRootStateTransport();
    localStorage.clear();
  });

  afterEach(() => {
    transport.restore();
    localStorage.clear();
    vi.clearAllTimers();
  });

  it.each(OVERLAY_ORDER)(
    "вариант %s показывает трек браузера с бейджем",
    async variantId => {
      selectVariant(variantId);
      seedOverlayStore({
        withTrack: false,
        videoState: PlayerStateVideoStateEnum.Video,
        browserTrack: browserTrack(),
      });

      render(<StreamOverlayHost />);

      const expectedTestId =
        variantId === "classic"
          ? "sr-overlay-classic"
          : `sr-overlay-${variantId}`;
      expect(
        await screen.findByTestId(expectedTestId, undefined, {
          timeout: 10_000,
        })
      ).toBeInTheDocument();
      const badges = await screen.findAllByTestId("browser-track-badge");
      expect(badges.length).toBeGreaterThan(0);
      expect(badges[0]).toHaveTextContent("Браузер");
      expect(badges[0]).toHaveTextContent("YouTube");
      expect(await screen.findByText(/Browser Song/)).toBeInTheDocument();
      if (variantId !== "minimal-chip" && variantId !== "classic") {
        expect(screen.getByText(/Browser Artist/)).toBeInTheDocument();
      }
      expect(screen.queryByText(/заказал/)).not.toBeInTheDocument();
    }
  );

  it("StreamOverlay показывает трек браузера вместо пустого состояния и возвращается к нему при очистке", async () => {
    selectVariant("classic");
    seedOverlayStore({
      withTrack: false,
      videoState: PlayerStateVideoStateEnum.Video,
      browserTrack: browserTrack({ source: "soundcloud", title: "Cloud Song" }),
    });

    render(<StreamOverlay isPrimary />);

    expect(
      await screen.findByTestId("obs-video-screen", undefined, {
        timeout: 10_000,
      })
    ).toBeInTheDocument();
    expect(
      await screen.findByTestId("player-browser-cover")
    ).toBeInTheDocument();
    expect(await screen.findByTestId("browser-track-badge")).toHaveTextContent(
      "SoundCloud"
    );
    expect(screen.getByText(/Cloud Song/)).toBeInTheDocument();
    expect(screen.getByTestId("infobar-browser-progress")).toBeInTheDocument();
    expect(screen.queryByTestId("obs-video-screen-commands")).toBeNull();
    expect(screen.queryByTestId("obs-video-screen-empty")).toBeNull();

    act(() => {
      seedOverlayStore({
        withTrack: false,
        videoState: PlayerStateVideoStateEnum.Video,
        browserTrack: null,
      });
    });

    expect(
      await screen.findByTestId("obs-video-screen-commands", undefined, {
        timeout: 5000,
      })
    ).toBeInTheDocument();
    expect(screen.queryByTestId("browser-track-badge")).toBeNull();
  });

  it("в аудио-режиме без трека и без browserTrack остаётся пустой экран", () => {
    selectVariant("classic");
    seedOverlayStore({
      withTrack: false,
      videoState: PlayerStateVideoStateEnum.AudioOnly,
      browserTrack: null,
    });

    render(<StreamOverlay isPrimary />);

    expect(screen.getByTestId("obs-video-screen-empty")).toBeInTheDocument();
    expect(screen.queryByTestId("browser-track-badge")).toBeNull();
  });

  it("реестр содержит все варианты, для которых проверен browserTrack", () => {
    expect(OVERLAY_ORDER).toEqual(Object.keys(OVERLAY_REGISTRY));
  });
});
