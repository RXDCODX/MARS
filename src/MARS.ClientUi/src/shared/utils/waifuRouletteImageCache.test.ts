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

  it("blob:/data: url возвращает как есть, пустой бросает", async () => {
    await expect(
      fetchRouletteImageDataUrl("blob:https://example.com/1")
    ).resolves.toBe("blob:https://example.com/1");
    await expect(fetchRouletteImageDataUrl("")).rejects.toThrow(
      "Image URL is empty."
    );
  });

  it("кеширует результат и дедуплицирует параллельные запросы", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      blob: async () => new Blob(["x"], { type: "image/png" }),
    });
    vi.stubGlobal("fetch", fetchMock);
    const url = "https://example.com/cache-a.png";

    const [a, b] = await Promise.all([
      fetchRouletteImageDataUrl(url),
      fetchRouletteImageDataUrl(url),
    ]);
    expect(a).toBe(b);
    expect(fetchMock).toHaveBeenCalledTimes(1);

    await fetchRouletteImageDataUrl(url);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("не-картинка в ответе отклоняется", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        blob: async () => new Blob(["x"], { type: "text/html" }),
      })
    );
    await expect(
      fetchRouletteImageDataUrl("https://example.com/not-image.png")
    ).rejects.toThrow("invalid content type");
  });

  it("ошибка FileReader отклоняет промис", async () => {
    class ErrorFileReader {
      result: string | null = null;
      error: Error | null = new Error("read fail");
      onload: (() => void) | null = null;
      onerror: (() => void) | null = null;
      readAsDataURL(): void {
        setTimeout(() => this.onerror?.(), 0);
      }
    }
    vi.stubGlobal("FileReader", ErrorFileReader);
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        blob: async () => new Blob(["x"], { type: "image/png" }),
      })
    );
    await expect(
      fetchRouletteImageDataUrl("https://example.com/reader-fail.png")
    ).rejects.toThrow("read fail");
  });

  it("очередь слотов: пятая загрузка ждёт освобождения", async () => {
    const pending: Array<{
      resolve: (value: unknown) => void;
    }> = [];
    const fetchMock = vi.fn(
      () =>
        new Promise(resolve => {
          pending.push({ resolve });
        })
    );
    vi.stubGlobal("fetch", fetchMock);

    const urls = [1, 2, 3, 4, 5].map(i => `https://example.com/slot-${i}.png`);
    const promises = urls.map(u => fetchRouletteImageDataUrl(u));

    const flush = async () => {
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();
    };
    await flush();
    expect(fetchMock).toHaveBeenCalledTimes(4);

    pending[0].resolve({
      ok: true,
      blob: async () => new Blob(["x"], { type: "image/png" }),
    });
    // освобождение слота идёт после FileReader (setTimeout 0) — ждём макротаски
    for (let i = 0; i < 5; i += 1) {
      await new Promise(resolve => setTimeout(resolve, 10));
    }
    expect(fetchMock).toHaveBeenCalledTimes(5);

    for (const p of pending) {
      p.resolve({
        ok: true,
        blob: async () => new Blob(["x"], { type: "image/png" }),
      });
    }
    await Promise.all(promises);
  });

  it("FileReader с не-строковым результатом отклоняет", async () => {
    class ArrayBufferReader {
      result: ArrayBuffer = new ArrayBuffer(2);
      onload: (() => void) | null = null;
      onerror: (() => void) | null = null;
      error: Error | null = null;
      readAsDataURL(): void {
        setTimeout(() => this.onload?.(), 0);
      }
    }
    vi.stubGlobal("FileReader", ArrayBufferReader);
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        blob: async () => new Blob(["x"], { type: "image/png" }),
      })
    );
    await expect(
      fetchRouletteImageDataUrl("https://example.com/arraybuffer.png")
    ).rejects.toThrow("could not be converted");
  });

  it("hydrate с пустым image оставляет приз как есть, с хорошим — заменяет", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        blob: async () => new Blob(["x"], { type: "image/png" }),
      })
    );
    const prizes = await hydrateRoulettePrizeImages([
      { id: "empty", image: "", text: "e" },
      { id: "full", image: "https://example.com/hydrate.png", text: "f" },
    ]);
    expect(prizes[0].image).toBe("");
    expect(prizes[1].image).toBe("data:image/png;base64,AAAA");
  });
});
