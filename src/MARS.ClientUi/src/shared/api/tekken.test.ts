import { describe, expect, it, vi } from "vitest";

import { TekkenApi } from "./tekken";

describe("TekkenApi", () => {
  it("все методы делегируют в request и разворачивают конверт", async () => {
    const api = new TekkenApi();
    const request = vi.fn(async (config: unknown) => {
      void config;
      return { data: { data: { ok: true } } };
    });
    (api as never as { request: unknown }).request = request;

    await expect(api.getStatus()).resolves.toEqual({ ok: true });
    await expect(api.previewTarget("3S0-0001")).resolves.toEqual({
      ok: true,
    });
    await expect(api.confirmTarget("3S0-0001")).resolves.toEqual({
      ok: true,
    });
    await expect(api.clearTarget()).resolves.toEqual({ ok: true });
    await expect(api.updateSettings(30)).resolves.toEqual({ ok: true });
    await expect(api.refresh()).resolves.toEqual({ ok: true });
    await expect(api.getOverlay()).resolves.toEqual({ ok: true });

    const calls = request.mock.calls.map(
      call =>
        call[0] as unknown as { path: string; method: string; body?: unknown }
    );
    expect(calls.map(call => [call.path, call.method])).toEqual([
      ["/api/Tekken/status", "GET"],
      ["/api/Tekken/target/preview", "POST"],
      ["/api/Tekken/target/confirm", "POST"],
      ["/api/Tekken/target", "DELETE"],
      ["/api/Tekken/settings", "PUT"],
      ["/api/Tekken/refresh", "POST"],
      ["/api/Tekken/overlay", "GET"],
    ]);
    expect(calls[1]?.body).toEqual({ tekkenId: "3S0-0001" });
    expect(calls[2]?.body).toEqual({ tekkenId: "3S0-0001" });
    expect(calls[4]?.body).toEqual({ pollIntervalSeconds: 30 });
    expect(request).toHaveBeenCalledTimes(7);
  });
});
