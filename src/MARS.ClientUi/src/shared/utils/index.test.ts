import { describe, expect, it } from "vitest";

import {
  arrayExcept,
  clampToViewport,
  getFileExtensionWithoutDot,
  hexToRgba,
  isWhiteColor,
} from "./index";

describe("shared utils", () => {
  it("getFileExtensionWithoutDot", () => {
    expect(getFileExtensionWithoutDot(".png")).toBe("png");
    expect(getFileExtensionWithoutDot("png")).toBe("png");
    expect(getFileExtensionWithoutDot(null)).toBeNull();
  });

  it("isWhiteColor", () => {
    expect(isWhiteColor("white")).toBe(true);
    expect(isWhiteColor("#ffffff")).toBe(true);
    expect(isWhiteColor("rgb(255, 255, 255)")).toBe(true);
    expect(isWhiteColor("#000000")).toBeUndefined();
  });

  it("hexToRgba", () => {
    expect(hexToRgba("#fff", 0.5)).toBe("rgba(255, 255, 255, 0.5)");
    expect(hexToRgba("#FF5733")).toBe("rgba(255, 87, 51, 1)");
    expect(hexToRgba("#FF5733", 0.7)).toBe("rgba(255, 87, 51, 0.7)");
  });

  it("arrayExcept", () => {
    expect(arrayExcept([1, 2], [2, 3])).toEqual([1, 3]);
    expect(arrayExcept([1, 2], [2, 3], (a, b) => a === b)).toEqual([1, 3]);
  });

  it("clampToViewport", () => {
    Object.defineProperty(window, "innerWidth", { value: 100, writable: true });
    Object.defineProperty(window, "innerHeight", { value: 100, writable: true });
    expect(clampToViewport(200, 200, 10, 10)).toEqual({ left: 90, top: 90 });
    expect(clampToViewport(-5, -5, 10, 10)).toEqual({ left: 0, top: 0 });
  });
});