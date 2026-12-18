import { describe, expect, it } from "vitest";

import {
  type EmoteCatalogItem,
  getEmoteUrlsFromText,
  parseEmoteSegments,
  resolveEmoteMap,
} from "./emoteText";

const item = (
  overrides: Partial<EmoteCatalogItem> & Pick<EmoteCatalogItem, "name">
): EmoteCatalogItem => ({
  provider: "7tv",
  scope: "global",
  emoteId: `${overrides.provider ?? "7tv"}-${overrides.scope ?? "global"}-${overrides.name}`,
  imageUrl: `/api/Twitch/emotes/${overrides.provider ?? "7tv"}/${overrides.scope ?? "global"}/${overrides.name}/image`,
  ...overrides,
});

describe("emoteText", () => {
  it("resolveEmoteMap: канал важнее глобала, между провайдерами 7TV > BTTV > FFZ > Twitch", () => {
    const map = resolveEmoteMap(
      [
        item({ name: "same", provider: "7tv", scope: "global" }),
        item({ name: "same", provider: "bttv", scope: "channel" }),
        item({ name: "provider", provider: "twitch", scope: "global" }),
        item({ name: "provider", provider: "ffz", scope: "global" }),
        item({ name: "provider", provider: "7tv", scope: "global" }),
      ],
      ""
    );

    expect(map.get("same")?.provider).toBe("bttv");
    expect(map.get("same")?.scope).toBe("channel");
    expect(map.get("provider")?.provider).toBe("7tv");
  });

  it("resolveEmoteMap подставляет apiBase и отбрасывает внешние URL", () => {
    const map = resolveEmoteMap(
      [
        item({
          name: "ok",
          imageUrl: "/api/Twitch/emotes/7tv/global/ok/image",
        }),
        item({
          name: "external",
          imageUrl: "https://cdn.7tv.app/emote/x/4x.webp",
        }),
      ],
      "http://localhost:9155"
    );

    expect(map.get("ok")?.imageUrl).toBe(
      "http://localhost:9155/api/Twitch/emotes/7tv/global/ok/image"
    );
    expect(map.has("external")).toBe(false);
  });

  it("parseEmoteSegments заменяет целые слова и :name:, сохраняя пробелы и текст", () => {
    const map = resolveEmoteMap(
      [
        item({ name: "pepeLaugh", scope: "channel" }),
        item({ name: ":tf:", provider: "bttv", scope: "global" }),
      ],
      ""
    );

    const segments = parseEmoteSegments(
      "Привет  pepeLaugh\nи :pepeLaugh: и :tf: и pepeLaughX",
      map
    );

    expect(segments).toEqual([
      { type: "text", content: "Привет  " },
      { type: "emote", emote: expect.objectContaining({ name: "pepeLaugh" }) },
      { type: "text", content: "\nи " },
      { type: "emote", emote: expect.objectContaining({ name: "pepeLaugh" }) },
      { type: "text", content: " и " },
      { type: "emote", emote: expect.objectContaining({ name: ":tf:" }) },
      { type: "text", content: " и pepeLaughX" },
    ]);
  });

  it("getEmoteUrlsFromText возвращает только картинки эмодзи", () => {
    const map = resolveEmoteMap(
      [item({ name: "Kappa", provider: "twitch" })],
      ""
    );
    expect(getEmoteUrlsFromText("hello Kappa Kappa", map)).toEqual([
      "/api/Twitch/emotes/twitch/global/Kappa/image",
      "/api/Twitch/emotes/twitch/global/Kappa/image",
    ]);
    expect(getEmoteUrlsFromText("", map)).toEqual([]);
  });
});
