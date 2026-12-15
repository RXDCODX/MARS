import { describe, expect, it, vi } from "vitest";

import { SteamApi } from "./steam";

describe("SteamApi", () => {
  it("все методы делегируют в request и разворачивают конверт", async () => {
    const api = new SteamApi();
    const request = vi.fn(async (..._args: unknown[]) => ({
      data: { data: { ok: true } },
    }));
    (api as never as { request: unknown }).request = request;

    await expect(api.getAccount()).resolves.toEqual({ ok: true });
    await expect(api.startQr()).resolves.toEqual({ ok: true });
    await expect(api.pollQr()).resolves.toEqual({ ok: true });
    await expect(api.login({ login: "l", password: "p" })).resolves.toEqual({
      ok: true,
    });
    await expect(api.deleteAccount()).resolves.toBeUndefined();
    await expect(api.resolve("input")).resolves.toEqual({ ok: true });
    await expect(api.listStreamers()).resolves.toEqual({ ok: true });
    await expect(
      api.createStreamer({ twitchLogin: "t", isEnabled: true })
    ).resolves.toEqual({ ok: true });
    await expect(
      api.updateStreamer(1, { twitchLogin: "t", isEnabled: true })
    ).resolves.toEqual({ ok: true });
    await expect(api.deleteStreamer(1)).resolves.toBeUndefined();
    await expect(
      api.createTarget(2, {
        steamId64: "7",
        isEnabled: true,
        sendNonJoinableLobbies: false,
      })
    ).resolves.toEqual({ ok: true });
    await expect(
      api.updateTarget(3, {
        steamId64: "7",
        isEnabled: true,
        sendNonJoinableLobbies: false,
      })
    ).resolves.toEqual({ ok: true });
    await expect(api.deleteTarget(3)).resolves.toBeUndefined();
    await expect(api.getState()).resolves.toEqual({ ok: true });

    const paths = request.mock.calls.map(
      call => (call[0] as unknown as { path: string }).path
    );
    expect(paths).toContain("/api/Steam/account");
    expect(paths).toContain("/api/Steam/streamers/1");
    expect(paths).toContain("/api/Steam/streamers/2/targets");
    expect(paths).toContain("/api/Steam/targets/3");
    expect(paths).toContain("/api/Steam/state");
    expect(request).toHaveBeenCalledTimes(14);
  });
});
