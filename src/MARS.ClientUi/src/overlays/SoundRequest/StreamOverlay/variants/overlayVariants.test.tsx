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

import {
  OVERLAY_ORDER,
  OVERLAY_REGISTRY,
  type StreamOverlayVariantId,
} from "./registry";
import { StreamOverlayHost } from "./StreamOverlayHost";
import { OVERLAY_STORAGE_KEY } from "./useSelectedOverlay";
import { seedOverlayStore } from "./__fixtures__/seedOverlayStore";

/** `classic` оставлен на прежней полноэкранной вёрстке — его не переделываем. */
const CARD_VARIANTS = OVERLAY_ORDER.filter(
  variantId => variantId !== "classic"
) as Exclude<StreamOverlayVariantId, "classic">[];

const selectVariant = (variantId: StreamOverlayVariantId) => {
  window.localStorage.setItem(OVERLAY_STORAGE_KEY, variantId);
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

describe("StreamOverlayHost", () => {
  let transport: RootStateTransport;

  beforeEach(() => {
    transport = installRootStateTransport();
  });

  afterEach(() => {
    transport.restore();
    window.localStorage.clear();
  });

  it("рендерит классический вариант с названием трека", async () => {
    selectVariant("classic");
    seedOverlayStore();

    render(<StreamOverlayHost />);

    expect(
      await screen.findByText(/Nightcall/, undefined, { timeout: 5000 })
    ).toBeInTheDocument();
  });

  it("без трека показывает подсказки команд", async () => {
    selectVariant("lower-third");
    seedOverlayStore({ withTrack: false });

    render(<StreamOverlayHost />);

    expect(await screen.findByTestId("overlay-idle")).toBeInTheDocument();
  });

  describe.each(CARD_VARIANTS)("вариант %s", variantId => {
    const variantTestId = `sr-overlay-${variantId}`;

    it("в режиме видео показывает видео и плашку", async () => {
      selectVariant(variantId);
      seedOverlayStore({ videoState: PlayerStateVideoStateEnum.Video });

      render(<StreamOverlayHost />);

      expect(
        await screen.findByTestId(variantTestId, undefined, { timeout: 5000 })
      ).toHaveAttribute("data-video-state", "video");
      expect(screen.getByTestId("overlay-video")).toBeInTheDocument();
      expect(screen.getByText(/Nightcall/)).toBeInTheDocument();
    });

    it("без видео показывает обложку вместо кадра", async () => {
      selectVariant(variantId);
      seedOverlayStore({ videoState: PlayerStateVideoStateEnum.NoVideo });

      render(<StreamOverlayHost />);

      expect(
        await screen.findByTestId(variantTestId, undefined, { timeout: 5000 })
      ).toHaveAttribute("data-video-state", "no-video");
      expect(screen.queryByTestId("overlay-video")).not.toBeInTheDocument();
      expect(screen.getAllByTestId("overlay-backdrop").length).toBeGreaterThan(
        0
      );
      expect(screen.getByText(/Nightcall/)).toBeInTheDocument();
    });

    it("в режиме только аудио не рендерит ни одного пикселя", async () => {
      selectVariant(variantId);
      seedOverlayStore({ videoState: PlayerStateVideoStateEnum.AudioOnly });

      const { container } = render(<StreamOverlayHost />);

      const host = container.querySelector("[data-overlay-variant]");

      await waitFor(() => expect(host?.childElementCount).toBe(0));

      expect(
        container.querySelector('[data-testid^="sr-overlay-"]')
      ).not.toBeInTheDocument();
      expect(screen.queryByText(/Nightcall/)).not.toBeInTheDocument();
    });
  });
});
