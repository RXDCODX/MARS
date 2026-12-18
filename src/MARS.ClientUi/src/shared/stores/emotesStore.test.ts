import { beforeEach, describe, expect, it, vi } from "vitest";

import useEmotesStore from "./emotesStore";

const catalogItem = (name: string, provider = "7tv", scope = "global") => ({
  provider,
  scope,
  emoteId: `${provider}-${scope}-${name}`,
  name,
  flags: 0,
  animated: false,
  zeroWidth: false,
  width: 112,
  height: 112,
  imageUrl: `/api/Twitch/emotes/${provider}/${scope}/${name}/image`,
});

describe("emotesStore", () => {
  beforeEach(() => {
    useEmotesStore.getState().reset();
    vi.restoreAllMocks();
  });

  it("загружает каталог один раз и строит карту с приоритетом", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({
        success: true,
        result: [
          catalogItem("same", "twitch", "global"),
          catalogItem("same", "7tv", "channel"),
        ],
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    await useEmotesStore.getState().ensureLoaded();
    await useEmotesStore.getState().ensureLoaded();

    expect(fetchMock).toHaveBeenCalledTimes(1);
    expect(fetchMock).toHaveBeenCalledWith(
      "/api/Twitch/emotes",
      expect.objectContaining({ headers: { Accept: "application/json" } })
    );
    const state = useEmotesStore.getState();
    expect(state.status).toBe("ready");
    expect(state.emotes.get("same")?.imageUrl).toBe(
      "/api/Twitch/emotes/7tv/channel/same/image"
    );
  });

  it("дедуплицирует параллельные загрузки", async () => {
    let resolveFetch!: (value: unknown) => void;
    const fetchMock = vi.fn(
      () =>
        new Promise(resolve => {
          resolveFetch = resolve;
        })
    );
    vi.stubGlobal("fetch", fetchMock);

    const first = useEmotesStore.getState().ensureLoaded();
    const second = useEmotesStore.getState().ensureLoaded();
    expect(fetchMock).toHaveBeenCalledTimes(1);

    resolveFetch({
      ok: true,
      json: async () => ({ success: true, result: [] }),
    });
    await Promise.all([first, second]);
    expect(useEmotesStore.getState().status).toBe("ready");
  });

  it("сохраняет ошибку и позволяет повторить загрузку", async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce({ ok: false, status: 503 })
      .mockResolvedValueOnce({
        ok: true,
        json: async () => ({ success: true, data: [] }),
      });
    vi.stubGlobal("fetch", fetchMock);

    await useEmotesStore.getState().ensureLoaded();
    expect(useEmotesStore.getState().status).toBe("error");
    expect(useEmotesStore.getState().error).toContain("503");

    await useEmotesStore.getState().ensureLoaded();
    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(useEmotesStore.getState().status).toBe("ready");
  });

  it("обрабатывает success=false и сетевую ошибку", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({
          success: false,
          errorMessage: "Каталог недоступен",
        }),
      })
    );
    await useEmotesStore.getState().ensureLoaded();
    expect(useEmotesStore.getState().error).toBe("Каталог недоступен");

    useEmotesStore.getState().reset();
    vi.stubGlobal(
      "fetch",
      vi.fn().mockRejectedValue(new Error("network down"))
    );
    await useEmotesStore.getState().ensureLoaded();
    expect(useEmotesStore.getState().error).toBe("network down");
  });
});
