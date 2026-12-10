import "@testing-library/jest-dom/vitest";

import { describe, expect, it } from "vitest";

import {
  DEFAULT_LAYOUT_ID,
  isSoundRequestLayoutId,
  LAYOUT_ORDER,
  LAYOUT_REGISTRY,
} from "./layouts";

describe("реестр раскладок пульта", () => {
  it("содержит все раскладки из порядка и не содержит лишних", () => {
    expect(LAYOUT_ORDER).toEqual(Object.keys(LAYOUT_REGISTRY));
  });

  it("у каждой раскладки есть компонент, подпись и подсказка", () => {
    for (const layoutId of LAYOUT_ORDER) {
      const definition = LAYOUT_REGISTRY[layoutId];

      expect(definition.id).toBe(layoutId);
      expect(definition.component).toBeTypeOf("object");
      expect(definition.label.trim().length).toBeGreaterThan(0);
      expect(definition.hint.trim().length).toBeGreaterThan(0);
      expect(definition.accent).toMatch(/^#[0-9a-f]{6}$/i);
    }
  });

  it("дефолтная раскладка входит в реестр", () => {
    expect(LAYOUT_ORDER).toContain(DEFAULT_LAYOUT_ID);
  });

  it("распознаёт только известные идентификаторы", () => {
    expect(isSoundRequestLayoutId("hud")).toBe(true);
    expect(isSoundRequestLayoutId("classic")).toBe(true);
    expect(isSoundRequestLayoutId("unknown")).toBe(false);
    expect(isSoundRequestLayoutId(null)).toBe(false);
    expect(isSoundRequestLayoutId(undefined)).toBe(false);
  });
});
