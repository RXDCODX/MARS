import { setupServer } from "msw/node";
import { afterAll, afterEach, beforeAll, describe, expect, it } from "vitest";

import { storybookHandlers } from "./mswHandlers";

const server = setupServer(...storybookHandlers);

beforeAll(() => {
  server.listen({ onUnhandledRequest: "bypass" });
});

afterEach(() => {
  server.resetHandlers();
});

afterAll(() => {
  server.close();
});

const BASE = "http://localhost:3000";

describe("storybook msw handlers", () => {
  it.each([
    "/api/WaifuRoll/prizes/frogs",
    "/api/WaifuRoll/prizes/fumos",
    "/api/WaifuRoll/prizes/miku",
    "/api/WaifuRoll/prizes/waifus",
  ])("каталог призов %s отдаёт OperationResult-массив", async path => {
    const response = await fetch(`${BASE}${path}`);
    expect(response.status).toBe(200);
    const body = (await response.json()) as {
      success: boolean;
      result: Array<{ id: string; image: string; text: string }>;
    };
    expect(body.success).toBe(true);
    expect(body.result.length).toBeGreaterThan(0);
    expect(body.result[0].image).toBeTruthy();
  });

  it("зрители титров: 20 записей с ролями", async () => {
    const response = await fetch(`${BASE}/api/RxdcodxViewers/all`);
    const body = (await response.json()) as {
      result: Array<{ twitchUser: { isModerator: boolean } }>;
    };
    expect(body.result).toHaveLength(20);
    expect(body.result[0].twitchUser.isModerator).toBe(true);
  });

  it("стример отдаётся как RXDCODX", async () => {
    const response = await fetch(`${BASE}/api/TwitchUsers/streamer`);
    const body = (await response.json()) as {
      result: { displayName: string; isBroadcaster: boolean };
    };
    expect(body.result.displayName).toBe("RXDCODX");
    expect(body.result.isBroadcaster).toBe(true);
  });

  it("RootState GET отвечает «не найдена», POST — success", async () => {
    const missing = await fetch(`${BASE}/api/RootState/SoundRequestProvider`);
    const missingBody = (await missing.json()) as {
      success: boolean;
      message: string;
    };
    expect(missingBody.success).toBe(false);
    expect(missingBody.message).toContain("SoundRequestProvider");

    const saved = await fetch(`${BASE}/api/RootState`, { method: "POST" });
    expect(((await saved.json()) as { success: boolean }).success).toBe(true);
  });

  it("каталог эмодзи содержит 7TV, BTTV, FFZ и Twitch и отдаёт картинки", async () => {
    const response = await fetch(`${BASE}/api/Twitch/emotes`);
    const body = (await response.json()) as {
      success: boolean;
      result: Array<{ provider: string; imageUrl: string }>;
    };

    expect(body.success).toBe(true);
    expect(body.result.map(emote => emote.provider).sort()).toEqual([
      "7tv",
      "bttv",
      "ffz",
      "twitch",
    ]);

    for (const emote of body.result) {
      const image = await fetch(`${BASE}${emote.imageUrl}`);
      expect(image.status).toBe(200);
      expect(image.headers.get("content-type")).toMatch(/^image\//);
      expect((await image.arrayBuffer()).byteLength).toBeGreaterThan(0);
    }
  });

  it("proxy без url даёт 400", async () => {
    const response = await fetch(`${BASE}/api/WaifuRoll/images/proxy`);
    expect(response.status).toBe(400);
  });

  it("proxy проксирует через fetch вложенного URL", async () => {
    const target = encodeURIComponent(`${BASE}/api/WaifuRoll/prizes/frogs`);
    const response = await fetch(
      `${BASE}/api/WaifuRoll/images/proxy?url=${target}`
    );
    expect(response.status).toBe(200);
    const body = (await response.json()) as { success: boolean };
    expect(body.success).toBe(true);
  });
});
