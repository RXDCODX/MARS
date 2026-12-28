import { describe, expect, it } from "vitest";

import { CONTROL_ROOM_PAGES, SWAGGER_ENTRIES } from "./headerNavigation";

/**
 * Документы, которые агрегатор Gateway регистрирует в Swagger UI:
 * `c.SwaggerEndpoint(..., $"MARS.{serviceName}")`, где `serviceName` — ключи
 * `ServiceEndpoints`. Список фиксирует связь пункта меню с документом.
 */
const EXPECTED_DOC_NAMES = [
  "MARS.TwitchCore",
  "MARS.WaifuGacha",
  "MARS.Shikimori",
  "MARS.Telegram",
  "MARS.Discord",
  "MARS.Commands",
  "MARS.SoundRequest",
  "MARS.TTS",
  "MARS.OBS",
  "MARS.Alerts",
  "MARS.Scoreboard",
  "MARS.MediaStorage",
  "MARS.Admin",
];

const serviceEntries = SWAGGER_ENTRIES.filter(
  entry => entry.docName !== undefined
);

describe("CONTROL_ROOM_PAGES", () => {
  it("содержит страницу Tekken", () => {
    expect(CONTROL_ROOM_PAGES).toContainEqual(
      expect.objectContaining({ label: "Tekken", path: "/tekken" })
    );
  });

  it("содержит страницу Cookies медиа", () => {
    expect(CONTROL_ROOM_PAGES).toContainEqual(
      expect.objectContaining({
        label: "Cookies медиа",
        path: "/media-cookies",
      })
    );
  });

  it("содержит страницу Голосовые клипы", () => {
    expect(CONTROL_ROOM_PAGES).toContainEqual(
      expect.objectContaining({
        label: "Голосовые клипы",
        path: "/voice-clips",
        icon: "🎙️",
      })
    );
  });

  it("содержит страницу Discord", () => {
    expect(CONTROL_ROOM_PAGES).toContainEqual(
      expect.objectContaining({ label: "Discord", path: "/discord" })
    );
  });
});

describe("SWAGGER_ENTRIES", () => {
  it("не содержит dev-адресов: все ссылки ведут на агрегатор Gateway", () => {
    for (const entry of SWAGGER_ENTRIES) {
      expect(entry.href).not.toContain("localhost");
      expect(entry.href).not.toMatch(/^https?:/);
      expect(entry.href.startsWith("/swagger")).toBe(true);
    }
  });

  it("пункт Gateway открывает корень агрегатора", () => {
    const gateway = SWAGGER_ENTRIES[0];

    expect(gateway.key).toBe("gateway-swagger");
    expect(gateway.href).toBe("/swagger");
    expect(gateway.docName).toBeUndefined();
  });

  it("каждый сервисный пункт — deep-link на документ MARS.<PascalCase>", () => {
    expect(serviceEntries).toHaveLength(EXPECTED_DOC_NAMES.length);
    expect(serviceEntries.map(entry => entry.docName).sort()).toEqual(
      [...EXPECTED_DOC_NAMES].sort()
    );

    for (const entry of serviceEntries) {
      expect(entry.docName).toMatch(/^MARS\.[A-Z][A-Za-z0-9]*$/);
      expect(entry.href).toBe(
        `/swagger/?urls.primaryName=${encodeURIComponent(entry.docName ?? "")}`
      );
    }
  });

  it("сохраняет число пунктов и уникальность key/testId", () => {
    const keys = SWAGGER_ENTRIES.map(entry => entry.key);
    const testIds = SWAGGER_ENTRIES.map(entry => entry.testId);

    expect(SWAGGER_ENTRIES).toHaveLength(EXPECTED_DOC_NAMES.length + 1);
    expect(new Set(keys).size).toBe(keys.length);
    expect(new Set(testIds).size).toBe(testIds.length);
  });

  it("делит меню перед первым сервисом", () => {
    const dividers = SWAGGER_ENTRIES.filter(entry => entry.dividerBefore);

    expect(dividers).toHaveLength(1);
    expect(dividers[0].key).toBe("twitch-core");
  });
});
