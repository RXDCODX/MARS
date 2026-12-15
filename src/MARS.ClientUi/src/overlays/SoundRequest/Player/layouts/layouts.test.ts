import { describe, expect, it } from "vitest";

import {
  DEFAULT_LAYOUT_ID,
  isSoundRequestLayoutId,
  LAYOUT_ORDER,
  LAYOUT_REGISTRY,
} from "./layouts";

describe("sound request layouts", () => {
  it("имеет классическую раскладку по умолчанию", () => {
    expect(DEFAULT_LAYOUT_ID).toBe("classic");
    expect(LAYOUT_REGISTRY[DEFAULT_LAYOUT_ID].id).toBe("classic");
  });

  it("содержит все раскладки в реестре и порядке без дублей", () => {
    expect(LAYOUT_ORDER).toEqual(Object.keys(LAYOUT_REGISTRY));
    expect(new Set(LAYOUT_ORDER).size).toBe(LAYOUT_ORDER.length);
    for (const id of LAYOUT_ORDER) {
      const layout = LAYOUT_REGISTRY[id];
      expect(layout.id).toBe(id);
      expect(typeof layout.label).toBe("string");
      expect(layout.label.length).toBeGreaterThan(0);
      expect(typeof layout.hint).toBe("string");
      expect(layout.hint.length).toBeGreaterThan(0);
      expect(typeof layout.accent).toBe("string");
      expect(layout.accent).toMatch(/^#/);
      expect(layout.component).toBeTruthy();
    }
  });

  it("проверяет идентификатор раскладки", () => {
    expect(isSoundRequestLayoutId("classic")).toBe(true);
    expect(isSoundRequestLayoutId("hud")).toBe(true);
    expect(isSoundRequestLayoutId("unknown")).toBe(false);
    expect(isSoundRequestLayoutId(undefined)).toBe(false);
    expect(isSoundRequestLayoutId(42)).toBe(false);
    expect(isSoundRequestLayoutId(null)).toBe(false);
  });
});
