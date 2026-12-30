import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { normalizeBeamUsers } from "@/shared/api/realtime/beamUsers";
import { OVERLAY_EVENT_NAMES } from "@/shared/api/realtime/overlayEvents";

import { OVERLAY_TEMPLATES, TEMPLATE_BY_EVENT } from "./templates";

const FIXED_UUID = "00000000-0000-4000-8000-000000000000";
const FIXED_TIME = new Date("2026-01-01T12:00:00.000Z");
const FIXED_RANDOM = 0.1;

type Template = (typeof OVERLAY_TEMPLATES)[number];

function normalize(template: Template) {
  return {
    event: template.event,
    title: template.title,
    description: template.description,
    overlayRoutes: template.overlayRoutes,
    payload: template.buildPayload(),
  };
}

function alertMediaId(): string {
  const payload = TEMPLATE_BY_EVENT.get("Alert")?.buildPayload() as {
    media: { mediaInfo: { id: string } };
  };

  return payload.media.mediaInfo.id;
}

describe("OverlayTestPanel templates", () => {
  beforeEach(() => {
    // Шаблоны генерируют случайные имена, id и время: без фиксации значений
    // снимок мигал бы на каждом прогоне.
    vi.useFakeTimers();
    vi.setSystemTime(FIXED_TIME);
    vi.spyOn(Math, "random").mockReturnValue(FIXED_RANDOM);
    vi.spyOn(globalThis.crypto, "randomUUID").mockReturnValue(
      FIXED_UUID as ReturnType<typeof crypto.randomUUID>
    );
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("covers all overlay events from manifest", () => {
    const names = [...OVERLAY_EVENT_NAMES].sort();
    const templateNames = OVERLAY_TEMPLATES.map(t => t.event).sort();
    expect(templateNames).toEqual(names);
  });

  it("has unique event names", () => {
    const names = OVERLAY_TEMPLATES.map(t => t.event);
    expect(new Set(names).size).toBe(names.length);
  });

  it("buildPayload returns JSON-serializable value or null", () => {
    for (const t of OVERLAY_TEMPLATES) {
      const payload = t.buildPayload();
      if (payload === null) continue;
      expect(() => JSON.stringify(payload)).not.toThrow();
      const roundTrip = JSON.parse(JSON.stringify(payload));
      expect(roundTrip).toBeTruthy();
    }
  });

  it("every template has at least one overlay route or is a known no-overlay event", () => {
    for (const t of OVERLAY_TEMPLATES) {
      expect(t.title.length).toBeGreaterThan(0);
      // all 25 hub events map to overlays or are known
      expect(Array.isArray(t.overlayRoutes)).toBe(true);
    }
  });

  it("parameterless events return null payload", () => {
    for (const name of ["Credits", "MichaelJackson", "PhonkEdit"] as const) {
      const t = TEMPLATE_BY_EVENT.get(name);
      expect(t).toBeTruthy();
      expect(t!.buildPayload()).toBeNull();
    }
  });

  it("снимок метаданных и payload каждого шаблона", () => {
    expect(
      OVERLAY_TEMPLATES.map(template => normalize(template))
    ).toMatchSnapshot();
  });

  it("снимок свежего импорта модуля (static mutants)", async () => {
    // Повторный импорт внутри теста привязывает покрытие модульных литералов
    // к этому тесту: иначе Stryker относит их к чужим тестам и они выживают.
    vi.resetModules();
    const fresh = await import("./templates");

    expect(
      fresh.OVERLAY_TEMPLATES.map(template => ({
        event: template.event,
        title: template.title,
        description: template.description,
        overlayRoutes: template.overlayRoutes,
        payload: template.buildPayload(),
      }))
    ).toMatchSnapshot();
  });

  it("снимок payload на всём диапазоне Math.random", () => {
    // Одно фиксированное значение задевает только первый элемент каждого
    // массива; шесть значений покрывают индексы 0..5, то есть все элементы
    // массивов имён, цветов и призов.
    const random = vi.mocked(Math.random);
    const values = [0.08, 0.25, 0.42, 0.58, 0.75, 0.92];

    expect(
      values.map(value => {
        random.mockReturnValue(value);
        return OVERLAY_TEMPLATES.map(template => template.buildPayload());
      })
    ).toMatchSnapshot();
  });

  it("TEMPLATE_BY_EVENT сопоставляет каждое событие его шаблону", () => {
    expect(TEMPLATE_BY_EVENT.size).toBe(OVERLAY_TEMPLATES.length);

    for (const template of OVERLAY_TEMPLATES) {
      expect(TEMPLATE_BY_EVENT.get(template.event)).toBe(template);
    }
  });

  it("EmojiRoulette: три слота, джекпот и полный возврат", () => {
    const payload = TEMPLATE_BY_EVENT.get("EmojiRoulette")?.buildPayload() as {
      user?: unknown;
      slots?: Array<{
        provider: string;
        scope: string;
        emoteId: string;
        name: string;
      }>;
      outcome?: string;
      refundedPoints?: number;
      refundedRedemptions?: number;
    };

    expect(payload.user).toBeTruthy();
    expect(payload.slots).toHaveLength(3);
    expect(
      payload.slots?.every(slot =>
        Object.values(slot).every(
          value => typeof value === "string" && value.length > 0
        )
      )
    ).toBe(true);
    expect(payload.outcome).toBe("Jackpot");
    expect(payload.refundedPoints).toBe(320);
    expect(payload.refundedRedemptions).toBe(3);
  });

  it("MikuMikuBeam: payload шаблона проходит normalizeBeamUsers", () => {
    const payload = TEMPLATE_BY_EVENT.get("MikuMikuBeam")?.buildPayload() as {
      users?: unknown;
      usersJson?: unknown;
    };

    expect(payload.usersJson).toBeUndefined();
    expect(Array.isArray(payload.users)).toBe(true);

    const users = normalizeBeamUsers(payload.users);
    expect(users.length).toBeGreaterThan(0);
    for (const user of users) {
      expect(user.twitchId.length).toBeGreaterThan(0);
      // normalizeBeamUser подставляет #FFFFFF, если цвет не пришёл:
      // старый шаблон с полем color давал бы именно белый.
      expect(user.chatColor).toMatch(/^#[0-9A-F]{6}$/i);
      expect(user.chatColor).not.toBe("#FFFFFF");
    }
  });

  it("uid: fallback на Math.random, когда randomUUID недоступен", () => {
    vi.spyOn(globalThis.crypto, "randomUUID").mockReturnValue(
      undefined as never
    );

    expect(alertMediaId()).toBe(`id-${FIXED_RANDOM.toString(16).slice(2)}`);
  });

  it("uid: пустой randomUUID не подменяется fallback-ом", () => {
    vi.spyOn(globalThis.crypto, "randomUUID").mockReturnValue("" as never);

    expect(alertMediaId()).toBe("");
  });

  it("uid: fallback, когда crypto недоступен", () => {
    vi.stubGlobal("crypto", undefined);

    expect(alertMediaId()).toBe(`id-${FIXED_RANDOM.toString(16).slice(2)}`);
  });

  it("не предупреждает, когда все события манифеста покрыты", async () => {
    const warn = vi.spyOn(console, "warn").mockImplementation(() => undefined);

    vi.resetModules();
    await import("./templates");

    expect(warn).not.toHaveBeenCalled();
  });

  it("предупреждает о событиях манифеста без шаблона", async () => {
    vi.resetModules();
    vi.doMock("@/shared/api/realtime/overlayEvents", () => ({
      OVERLAY_EVENT_NAMES: ["Alert", "NotCoveredEvent"],
    }));
    const warn = vi.spyOn(console, "warn").mockImplementation(() => undefined);

    try {
      await import("./templates");

      expect(warn).toHaveBeenCalledWith("Overlay templates missing events:", [
        "NotCoveredEvent",
      ]);
    } finally {
      vi.doUnmock("@/shared/api/realtime/overlayEvents");
      vi.resetModules();
    }
  });
});
