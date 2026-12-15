import { beforeEach, describe, expect, it, vi } from "vitest";

import { fetchRouletteImageDataUrl } from "./waifuRouletteImageCache";

describe("waifuRouletteImageCache", () => {
  beforeEach(() => {
    vi.restoreAllMocks();
  });

  it("возвращает data url как есть", async () => {
    await expect(fetchRouletteImageDataUrl("data:image/png;base64,AAA")).resolves.toBe(
      "data:image/png;base64,AAA"
    );
  });

  it("бросает ошибку для пустого url", async () => {
    await expect(fetchRouletteImageDataUrl("")).rejects.toThrow("Image URL is empty.");
  });
});