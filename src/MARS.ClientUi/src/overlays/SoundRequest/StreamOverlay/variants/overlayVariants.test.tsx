import "@testing-library/jest-dom/vitest";

import { render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

// ReactPlayer тянет youtube-video-element, который в jsdom падает на textTracks.
// Оверлею в тесте важен информационный слой, а не сам плеер.
vi.mock("react-player", () => ({ default: () => null }));

import { OVERLAY_ORDER, OVERLAY_REGISTRY } from "./registry";
import { StreamOverlayHost } from "./StreamOverlayHost";
import { OVERLAY_STORAGE_KEY } from "./useSelectedOverlay";
import { seedOverlayStore } from "./__fixtures__/seedOverlayStore";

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
  beforeEach(() => {
    seedOverlayStore();
  });

  afterEach(() => {
    window.localStorage.clear();
  });

  it.each(OVERLAY_ORDER)(
    "рендерит вариант %s с названием трека",
    async variantId => {
      window.localStorage.setItem(OVERLAY_STORAGE_KEY, variantId);

      render(<StreamOverlayHost />);

      expect(
        await screen.findByText(/Nightcall/, undefined, { timeout: 5000 })
      ).toBeInTheDocument();
    }
  );

  it("без трека показывает подсказки команд", async () => {
    window.localStorage.setItem(OVERLAY_STORAGE_KEY, "lower-third");
    seedOverlayStore({ withTrack: false });

    render(<StreamOverlayHost />);

    expect(await screen.findByTestId("overlay-idle")).toBeInTheDocument();
  });
});
