import axios from "axios";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { homeCardsApi } from "./homeCards";

vi.mock("axios", () => ({
  default: { get: vi.fn() },
}));

const mocked = vi.mocked(axios);
const ok = (data: unknown) => ({ data: { success: true, data } });

describe("homeCardsApi", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("waifuCount считает массив и даёт 0 для не-массива", async () => {
    mocked.get.mockResolvedValue(ok([1, 2, 3]));
    await expect(homeCardsApi.waifuCount()).resolves.toBe(3);

    mocked.get.mockResolvedValue(ok("nope"));
    await expect(homeCardsApi.waifuCount()).resolves.toBe(0);
  });

  it("soundRequest собирает очередь и текущий трек", async () => {
    mocked.get
      .mockResolvedValueOnce(ok([1, 2]))
      .mockResolvedValueOnce(ok("  Nightcall  "));
    await expect(homeCardsApi.soundRequest()).resolves.toEqual({
      queueCount: 2,
      // код проверяет trim, но возвращает строку как есть
      currentTrack: "  Nightcall  ",
    });
  });

  it("soundRequest с пустым/битым текущим треком даёт null", async () => {
    mocked.get.mockResolvedValueOnce(ok([])).mockResolvedValueOnce(ok("   "));
    await expect(homeCardsApi.soundRequest()).resolves.toEqual({
      queueCount: 0,
      currentTrack: null,
    });

    mocked.get
      .mockResolvedValueOnce(ok([1]))
      .mockResolvedValueOnce({ data: { success: false, message: "none" } });
    await expect(homeCardsApi.soundRequest()).resolves.toEqual({
      queueCount: 1,
      currentTrack: null,
    });
  });

  it("randomMemCount разворачивает конверт", async () => {
    mocked.get.mockResolvedValue(ok(42));
    await expect(homeCardsApi.randomMemCount()).resolves.toBe(42);
  });

  it("randomMemTypes маппит типы с подсчётами", async () => {
    mocked.get
      .mockResolvedValueOnce(
        ok([
          { id: 1, name: "A" },
          { id: 2, name: "B" },
        ])
      )
      .mockResolvedValueOnce(ok(5))
      .mockResolvedValueOnce(ok(7));
    await expect(homeCardsApi.randomMemTypes()).resolves.toEqual([
      { id: 1, name: "A", count: 5 },
      { id: 2, name: "B", count: 7 },
    ]);
  });
});
