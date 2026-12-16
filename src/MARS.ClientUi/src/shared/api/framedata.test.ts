import { describe, expect, it, vi } from "vitest";

import { FramedataApi } from "./framedata";

describe("FramedataApi", () => {
  it("делегирует запросы и разворачивает конверт OperationResult", async () => {
    const api = new FramedataApi();
    const request = vi.fn(async (config: unknown) => {
      void config;
      return { data: { data: [{ slug: "jin" }] } };
    });
    (api as never as { request: unknown }).request = request;

    await expect(api.getCharacters()).resolves.toEqual([{ slug: "jin" }]);
    await expect(api.getCharacter("devil-jin")).resolves.toEqual([
      { slug: "jin" },
    ]);
    await expect(
      api.search("devil jin 2+3", { limit: 20, offset: 5 })
    ).resolves.toEqual([{ slug: "jin" }]);
    await expect(api.addAlias("jin", "dj")).resolves.toEqual([{ slug: "jin" }]);
    await expect(api.removeAlias("jin", "dj")).resolves.toEqual([
      { slug: "jin" },
    ]);

    const calls = request.mock.calls.map(
      call =>
        call[0] as unknown as {
          path: string;
          method: string;
          body?: unknown;
          query?: unknown;
        }
    );
    expect(calls.map(call => [call.path, call.method])).toEqual([
      ["/api/Framedata/characters", "GET"],
      ["/api/Framedata/characters/devil-jin", "GET"],
      ["/api/Framedata/search", "GET"],
      ["/api/Framedata/characters/jin/aliases", "POST"],
      ["/api/Framedata/characters/jin/aliases/dj", "DELETE"],
    ]);
    expect(calls[2]?.query).toEqual({
      q: "devil jin 2+3",
      limit: 20,
      offset: 5,
    });
    expect(calls[3]?.body).toEqual({ alias: "dj" });
    expect(request).toHaveBeenCalledTimes(5);
  });
});
