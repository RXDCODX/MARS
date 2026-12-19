import "@testing-library/jest-dom/vitest";

import { render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

// ReactPlayer тянет youtube-video-element, который в jsdom падает на textTracks.
// Оверлею в тесте важен информационный слой, а не сам плеер.
vi.mock("react-player", () => ({ default: () => null }));

import { PlayerStateVideoStateEnum } from "@/shared/api";
import {
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import { seedOverlayStore } from "./__fixtures__/seedOverlayStore";
import {
  OVERLAY_ORDER,
  OVERLAY_REGISTRY,
  type StreamOverlayVariantId,
} from "./registry";
import { StreamOverlayHost } from "./StreamOverlayHost";
import { OVERLAY_STORAGE_KEY } from "./useSelectedOverlay";

/** `classic` оставлен на прежней полноэкранной вёрстке — его не переделываем. */
const CARD_VARIANTS = OVERLAY_ORDER.filter(
  variantId => variantId !== "classic"
) as Exclude<StreamOverlayVariantId, "classic">[];

const selectVariant = (variantId: StreamOverlayVariantId) => {
  localStorage.setItem(OVERLAY_STORAGE_KEY, variantId);
};

describe("реестр вариантов оверлея", () => {
  it("порядок и реестр не разошлись", () => {
    expect(OVERLAY_ORDER).toEqual(Object.keys(OVERLAY_REGISTRY));
  });

  it("у каждого варианта есть компонент, подпись и подсказка", () => {
    for (const variantId of OVERLAY_ORDER) {
      const definition = OVERLAY_REGISTRY[variantId];

      expect(definition.id).toBe(variantId);
      expect(["function", "object"]).toContain(typeof definition.component);
      expect(definition.label.trim().length).toBeGreaterThan(0);
      expect(definition.hint.trim().length).toBeGreaterThan(0);
      expect(definition.accent).toMatch(/^#[0-9a-f]{6}$/i);
    }
  });
});

interface ExternalAudioTrackSeed {
  url: string;
  videoId: string;
  mediaUrl: string;
  artworkUrl?: string;
}

const SOUNDCLOUD_TRACK: ExternalAudioTrackSeed = {
  url: "https://soundcloud.com/forss/flickermood",
  videoId: "soundcloud:293",
  mediaUrl: "/api/SoundRequest/cache/sc-293/audio.m4a",
  artworkUrl: "https://i1.sndcdn.com/artworks-000067273316-smsiqx-original.jpg",
};

const YANDEX_MUSIC_TRACK: ExternalAudioTrackSeed = {
  url: "https://music.yandex.ru/album/123/track/456",
  videoId: "yandexmusic:456",
  mediaUrl: "/api/SoundRequest/cache/ym-456/audio.mp3",
  artworkUrl: "https://music-avatars.music.yandex.net/placeholder/400x400",
};

const seedExternalAudioTrack = ({
  url,
  videoId,
  mediaUrl,
  artworkUrl,
}: ExternalAudioTrackSeed) => {
  const state = useStreamOverlayStore.getState();
  const playerState = state.playerState!;
  const queueItem = playerState.currentQueueItem!;
  const track = queueItem.track!;

  useStreamOverlayStore.setState({
    playerState: {
      ...playerState,
      currentQueueItem: {
        ...queueItem,
        track: {
          ...track,
          url,
          videoId,
          mediaUrl,
          mediaKind: "audio",
          cacheStatus: "ready",
          artworkUrl,
        },
      },
    },
  });
};

describe("StreamOverlayHost", () => {
  let transport: RootStateTransport;

  beforeEach(() => {
    transport = installRootStateTransport();
  });

  afterEach(() => {
    transport.restore();
    localStorage.clear();
  });

  it.each([
    ["SoundCloud", SOUNDCLOUD_TRACK],
    ["Яндекс.Музыка", YANDEX_MUSIC_TRACK],
  ])(
    "классический вариант для %s показывает обложку вместо видео",
    async (_provider, audioTrack) => {
      selectVariant("classic");
      seedOverlayStore({ videoState: PlayerStateVideoStateEnum.Video });
      seedExternalAudioTrack(audioTrack);

      render(<StreamOverlayHost />);

      expect(
        await screen.findByText(/Nightcall/, undefined, { timeout: 5000 })
      ).toBeInTheDocument();
      const cover = await screen.findByTestId("player-audio-cover");
      expect(cover.querySelector("img")).toHaveAttribute(
        "src",
        audioTrack.artworkUrl
      );
    }
  );

  it("внешний аудио-трек без обложки не показывает подложку в классическом варианте", async () => {
    selectVariant("classic");
    seedOverlayStore({ videoState: PlayerStateVideoStateEnum.Video });
    seedExternalAudioTrack({ ...YANDEX_MUSIC_TRACK, artworkUrl: undefined });

    render(<StreamOverlayHost />);

    expect(
      await screen.findByText(/Nightcall/, undefined, { timeout: 5000 })
    ).toBeInTheDocument();
    expect(screen.queryByTestId("player-audio-cover")).toBeNull();
  });

  it("рендерит классический вариант с названием трека", async () => {
    selectVariant("classic");
    seedOverlayStore();

    render(<StreamOverlayHost />);

    expect(
      await screen.findByText(/Nightcall/, undefined, { timeout: 5000 })
    ).toBeInTheDocument();
  });

  describe.each(CARD_VARIANTS)("вариант %s", variantId => {
    const variantTestId = `sr-overlay-${variantId}`;

    it("в режиме видео показывает видео и плашку", async () => {
      selectVariant(variantId);
      seedOverlayStore({ videoState: PlayerStateVideoStateEnum.Video });

      const { container } = render(<StreamOverlayHost />);

      expect(
        await screen.findByTestId(variantTestId, undefined, { timeout: 5000 })
      ).toHaveAttribute("data-video-state", "video");
      expect(screen.getByTestId("overlay-video")).toHaveAttribute(
        "data-hidden",
        "false"
      );
      if (variantId !== "blur-stage") {
        expect(
          container.querySelector('[data-testid="overlay-backdrop"]')
        ).toBeNull();
      }
      expect(screen.queryByTestId("overlay-audio-cover")).toBeNull();
      expect(screen.getByText(/Nightcall/)).toBeInTheDocument();
      expect(
        screen.getByRole("progressbar", { name: "Прогресс трека" })
      ).toHaveAttribute("aria-valuetext", "1:42 из 4:18");
    });

    it.each([
      ["SoundCloud", SOUNDCLOUD_TRACK],
      ["Яндекс.Музыка", YANDEX_MUSIC_TRACK],
    ])(
      "%s в режиме видео показывает обложку вместо видео",
      async (_provider, audioTrack) => {
        selectVariant(variantId);
        seedOverlayStore({ videoState: PlayerStateVideoStateEnum.Video });
        seedExternalAudioTrack(audioTrack);

        render(<StreamOverlayHost />);

        expect(
          await screen.findByTestId(variantTestId, undefined, {
            timeout: 5000,
          })
        ).toHaveAttribute("data-video-state", "video");
        const cover = await screen.findByTestId("overlay-audio-cover");
        expect(cover.querySelector("img")).toHaveAttribute(
          "src",
          audioTrack.artworkUrl
        );
        expect(
          screen.getByTestId("overlay-video").querySelector("video")
        ).toBeNull();
      }
    );

    it("без видео держит плеер скрытым для звука и не рисует полноэкранный размытый фон", async () => {
      selectVariant(variantId);
      seedOverlayStore({ videoState: PlayerStateVideoStateEnum.NoVideo });

      const { container } = render(<StreamOverlayHost />);

      expect(
        await screen.findByTestId(variantTestId, undefined, { timeout: 5000 })
      ).toHaveAttribute("data-video-state", "no-video");
      expect(screen.getByTestId("overlay-video")).toHaveAttribute(
        "data-hidden",
        "true"
      );
      expect(screen.getByTestId("overlay-video").className).toContain(
        "_hiddenPlayer_"
      );

      const backdropCount = container.querySelectorAll(
        '[data-testid="overlay-backdrop"]'
      ).length;
      if (variantId === "blur-stage") {
        // У Blur Stage остаётся только локальная подложка подписи, а не весь кадр.
        expect(backdropCount).toBe(1);
      } else {
        expect(backdropCount).toBe(0);
      }

      expect(screen.getByText(/Nightcall/)).toBeInTheDocument();
    });

    it("в режиме только аудио оставляет только скрытый плеер без видимого UI", async () => {
      selectVariant(variantId);
      seedOverlayStore({ videoState: PlayerStateVideoStateEnum.AudioOnly });

      const { container } = render(<StreamOverlayHost />);

      const host = container.querySelector("[data-overlay-variant]");

      await waitFor(() => expect(host?.childElementCount).toBe(1));
      expect(screen.getByTestId("overlay-video")).toHaveAttribute(
        "data-hidden",
        "true"
      );
      expect(
        container.querySelector('[data-testid="overlay-backdrop"]')
      ).toBeNull();
      expect(screen.queryByText(/Nightcall/)).not.toBeInTheDocument();
    });
  });
});
