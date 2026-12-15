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
  });

  it("содержит все раскладки в реестре и порядке", () => {
    expect(LAYOUT_ORDER).toHaveLength(Object.keys(LAYOUT_REGISTRY).length);
    for (const id of LAYOUT_ORDER) {
      expect(LAYOUT_REGISTRY[id].id).toBe(id);
    }
  });

  it("проверяет идентификатор раскладки", () => {
    expect(isSoundRequestLayoutId("classic")).toBe(true);
    expect(isSoundRequestLayoutId("unknown")).toBe(false);
    expect(isSoundRequestLayoutId(42)).toBe(false);
    expect(isSoundRequestLayoutId(null)).toBe(false);
  });
});