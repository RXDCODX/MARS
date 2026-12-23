import { setupServer } from "msw/node";
import { afterAll, afterEach, beforeAll, describe, expect, it } from "vitest";

import { STORY_COLORS, STORY_NAMES } from "./fixtures";
import { prizeImages } from "./media";
import { storyEmotes } from "./emotes";
import { prizeCatalog, storybookHandlers } from "./mswHandlers";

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
const ISO_NOW = "2026-01-01T00:00:00.000Z";

interface StoryFollower {
  userId: string;
  twitchUser: {
    twitchId: string;
    userLogin: string;
    displayName: string;
    profileImageUrl: string;
    chatColor: string;
    isModerator: boolean;
    isVip: boolean;
    isBroadcaster: boolean;
    followedAt: string;
    lastUpdated: string;
    createdAt: string;
    isInBlockList: boolean;
    isSimpleUser: boolean;
  };
}

const prizeCases = [
  {
    path: "/api/WaifuRoll/prizes/frogs",
    sounds: ["Жаба-ага", "Жаба-помидор", "Жаба-бык"],
  },
  { path: "/api/WaifuRoll/prizes/fumos", sounds: ["Cirno", "Reimu", "Marisa"] },
  {
    path: "/api/WaifuRoll/prizes/miku",
    sounds: ["Racing", "Ribbon", "Snow"],
  },
  {
    path: "/api/WaifuRoll/prizes/waifus",
    sounds: ["Хатсуне Мику", "Кагаминэ Рин", "Мэгурин"],
  },
] as const;

describe("storybook msw handlers", () => {
  it("prizeCatalog подставляет имя по умолчанию, если имя не передано", async () => {
    const response = prizeCatalog(["image-1", "image-2"], ["Первый приз"]);
    expect(await response.json()).toEqual({
      success: true,
      result: [
        { id: "1", image: "image-1", text: "Первый приз" },
        { id: "2", image: "image-2", text: "Приз 2" },
      ],
    });
  });

  it.each(prizeCases)(
    "каталог призов $path отдаёт OperationResult-массив",
    async ({ path, sounds }) => {
      const response = await fetch(`${BASE}${path}`);
      expect(response.status).toBe(200);
      const body = (await response.json()) as {
        success: boolean;
        result: Array<{ id: string; image: string; text: string }>;
      };
      expect(body.success).toBe(true);
      expect(body.result.map(entry => entry.id)).toEqual(["1", "2", "3"]);
      expect(body.result.map(entry => entry.text)).toEqual(sounds);
      const images = body.result.map(entry => entry.image);
      expect(images.every(image => image.length > 0)).toBe(true);
      expect(new Set(images).size).toBe(3);
    }
  );

  it("зрители титров: 20 записей с ролями и заполненными полями", async () => {
    const response = await fetch(`${BASE}/api/RxdcodxViewers/all`);
    const body = (await response.json()) as {
      success: boolean;
      result: StoryFollower[];
    };
    expect(body.success).toBe(true);
    expect(body.result).toHaveLength(20);
    expect(body.result[0]).toEqual({
      userId: "10001",
      twitchUser: {
        twitchId: "10001",
        userLogin: STORY_NAMES[1].toLowerCase(),
        displayName: STORY_NAMES[1],
        profileImageUrl: prizeImages.frogs[1],
        chatColor: STORY_COLORS[1],
        isModerator: true,
        isVip: false,
        isBroadcaster: false,
        followedAt: ISO_NOW,
        lastUpdated: ISO_NOW,
        createdAt: ISO_NOW,
        isInBlockList: false,
        isSimpleUser: false,
      },
    });
    expect(
      body.result.slice(0, 3).every(entry => entry.twitchUser.isModerator)
    ).toBe(true);
    expect(body.result.slice(3, 7).every(entry => entry.twitchUser.isVip)).toBe(
      true
    );
    expect(
      body.result.slice(7).every(entry => entry.twitchUser.isSimpleUser)
    ).toBe(true);
    expect(
      new Set(body.result.map(entry => entry.twitchUser.displayName)).size
    ).toBeGreaterThan(1);
  });

  it("стример отдаётся как RXDCODX", async () => {
    const response = await fetch(`${BASE}/api/TwitchUsers/streamer`);
    const body = (await response.json()) as {
      success: boolean;
      result: StoryFollower["twitchUser"];
    };
    expect(body.success).toBe(true);
    expect(body.result).toEqual({
      twitchId: "1",
      userLogin: "rxdcodx",
      displayName: "RXDCODX",
      profileImageUrl: prizeImages.frogs[0],
      chatColor: STORY_COLORS[0],
      isModerator: false,
      isVip: false,
      isBroadcaster: true,
      followedAt: ISO_NOW,
      lastUpdated: ISO_NOW,
      createdAt: ISO_NOW,
      isInBlockList: false,
      isSimpleUser: true,
    });
  });

  it("ConstantOverride GET отвечает «не найдено», POST — success", async () => {
    const missing = await fetch(
      `${BASE}/api/ConstantOverride/SOUND_REQUEST_LAYOUT`
    );
    const missingBody = (await missing.json()) as {
      success: boolean;
      message: string;
    };
    expect(missingBody).toEqual({
      success: false,
      message: "Переопределение для ключа 'SOUND_REQUEST_LAYOUT' не найдено",
    });

    const saved = await fetch(`${BASE}/api/ConstantOverride`, {
      method: "POST",
    });
    expect(((await saved.json()) as { success: boolean }).success).toBe(true);
  });

  it("каталог эмодзи содержит 7TV, BTTV, FFZ и Twitch и отдаёт картинки", async () => {
    const response = await fetch(`${BASE}/api/Twitch/emotes`);
    const body = (await response.json()) as {
      success: boolean;
      result: Array<{
        provider: string;
        scope: string;
        emoteId: string;
        name: string;
        imageUrl: string;
      }>;
    };

    expect(body.success).toBe(true);
    expect(body.result).toEqual(
      storyEmotes.map(({ assetUrl, contentType, ...entry }) => entry)
    );

    for (const emote of body.result) {
      const image = await fetch(`${BASE}${emote.imageUrl}`);
      expect(image.status).toBe(200);
      expect(image.headers.get("content-type")).toMatch(/^image\//);
      expect((await image.arrayBuffer()).byteLength).toBeGreaterThan(0);
    }

    const missing = await fetch(
      `${BASE}/api/Twitch/emotes/missing/global/unknown/image`
    );
    expect(missing.status).toBe(404);
  });

  it("proxy без url и с пустым url даёт 400", async () => {
    expect((await fetch(`${BASE}/api/WaifuRoll/images/proxy`)).status).toBe(
      400
    );
    expect(
      (await fetch(`${BASE}/api/WaifuRoll/images/proxy?url=`)).status
    ).toBe(400);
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

  it("proxy возвращает 404 для отсутствующей картинки и картинку эмодзи с типом", async () => {
    const missingTarget = encodeURIComponent(
      `${BASE}/api/Twitch/emotes/missing/global/unknown/image`
    );
    const missing = await fetch(
      `${BASE}/api/WaifuRoll/images/proxy?url=${missingTarget}`
    );
    expect(missing.status).toBe(404);

    const imageTarget = encodeURIComponent(`${BASE}${storyEmotes[0].imageUrl}`);
    const response = await fetch(
      `${BASE}/api/WaifuRoll/images/proxy?url=${imageTarget}`
    );
    expect(response.status).toBe(200);
    expect(response.headers.get("content-type")).toBe(
      storyEmotes[0].contentType
    );
    expect((await response.arrayBuffer()).byteLength).toBeGreaterThan(0);
  });
});
