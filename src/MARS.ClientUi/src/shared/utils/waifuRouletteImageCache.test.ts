import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  ROULETTE_PLACEHOLDER_IMAGE,
  fetchRouletteImageDataUrl,
  hydrateRoulettePrizeImages,
} from "./waifuRouletteImageCache";

class FakeFileReader {
  result = "data:image/png;base64,AAAA";
  onload: (() => void) | null = null;
  onerror: (() => void) | null = null;

  readAsDataURL(): void {
    setTimeout(() => this.onload?.(), 0);
  }
}

describe("waifuRouletteImageCache", () => {
  beforeEach(() => {
    vi.stubGlobal("FileReader", FakeFileReader);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("fetches through the same-origin proxy", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      blob: async () => new Blob(["x"], { type: "image/png" }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const url = "https://shikimori.io/system/characters/original/1.jpg?1";
    const dataUrl = await fetchRouletteImageDataUrl(url);

    expect(fetchMock).toHaveBeenCalledWith(
      `/api/WaifuRoll/images/proxy?url=${encodeURIComponent(url)}`,
      expect.objectContaining({ signal: expect.any(AbortSignal) })
    );
    expect(dataUrl).toBe("data:image/png;base64,AAAA");
  });

  it("returns the placeholder when proxy fetch fails", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({ ok: false, status: 502 })
    );

    const prizes = await hydrateRoulettePrizeImages([
      {
        id: "1",
        image: "https://shikimori.io/system/characters/original/missing.jpg",
        text: "x",
      },
    ]);

    expect(prizes[0].image).toBe(ROULETTE_PLACEHOLDER_IMAGE);
  });
});
