import { describe, expect, it } from "vitest";

import {
  AddBorderToElement,
  arrayExcept,
  clampToViewport,
  getCoordinates,
  getEmojisSrcFromText,
  getFileExtensionWithoutDot,
  getNotWhiteColor,
  getRandomColor,
  getRandomInt,
  getRandomRotation,
  hexToRgba,
  isWhiteColor,
  parseContent,
  replaceBadges,
  replaceEmotes,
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
    Object.defineProperty(window, "innerHeight", {
      value: 100,
      writable: true,
    });
    expect(clampToViewport(200, 200, 10, 10)).toEqual({ left: 90, top: 90 });
    expect(clampToViewport(-5, -5, 10, 10)).toEqual({ left: 0, top: 0 });
  });

  it("getRandomInt в обоих диапазонах", () => {
    for (let i = 0; i < 20; i++) {
      const v = getRandomInt(0, 1);
      expect(v).toBeGreaterThanOrEqual(0);
      expect(v).toBeLessThanOrEqual(1);
    }
    for (let i = 0; i < 20; i++) {
      const v = getRandomInt(5, 10);
      expect(v).toBeGreaterThanOrEqual(5);
      expect(v).toBeLessThanOrEqual(10);
    }
  });

  it("getRandomColor / getNotWhiteColor", () => {
    expect(getRandomColor(0.5)).toMatch(/^rgba\(\d+, \d+, \d+, 0.5\)$/);
    expect(getNotWhiteColor()).toMatch(/^rgba\(/);
  });

  it("hexToRgba бросает на неверной длине", () => {
    expect(() => hexToRgba("#FF57")).toThrow();
  });

  it("parseContent классифицирует текст, ссылки, изображения и видео", () => {
    expect(parseContent()).toBeUndefined();
    expect(parseContent("")).toBeUndefined();
    const parts = parseContent(
      "привет https://example.com/a.mp4 https://example.com/b.png https://example.com/page мир"
    );
    expect(parts?.map(p => p.type)).toEqual([
      "text",
      "video",
      "image",
      "link",
      "text",
    ]);
    expect(parts?.[0].content).toBe("привет");
    expect(parts?.at(-1)?.content).toBe("мир");
  });

  it("AddBorderToElement и getRandomRotation", () => {
    const info = {
      textInfo: { keyWordsColor: "#f00" },
      positionInfo: { isRotated: true, rotation: 10 },
    } as never;
    expect(AddBorderToElement(info)).toEqual({
      border: "6px solid #f00",
      borderRadius: "50px",
    });
    expect(getRandomRotation(info).transform).toMatch(/^rotate\(/);
    const flat = {
      positionInfo: { isRotated: false, rotation: 0 },
    } as never;
    expect(getRandomRotation(flat)).toEqual({});
  });

  it("getCoordinates: центрирование, явные координаты и случайная позиция", () => {
    Object.defineProperty(window, "innerWidth", {
      value: 1024,
      writable: true,
    });
    Object.defineProperty(window, "innerHeight", {
      value: 768,
      writable: true,
    });
    const el = document.createElement("div");
    Object.defineProperty(el, "offsetWidth", { value: 100 });
    Object.defineProperty(el, "offsetHeight", { value: 50 });
    const base = {
      width: 100,
      height: 50,
      randomCoordinates: false,
      isHorizontalCenter: false,
      isVerticallCenter: false,
      xCoordinate: undefined,
      yCoordinate: undefined,
    };
    const media = (positionInfo: object) =>
      ({ positionInfo: { ...base, ...positionInfo } }) as never;

    expect(
      getCoordinates(
        el,
        media({ isHorizontalCenter: true, isVerticallCenter: true })
      ).left
    ).toBe("50%");
    expect(
      getCoordinates(el, media({ isHorizontalCenter: true })).transform
    ).toBe("translateX(-50%)");
    expect(
      getCoordinates(el, media({ isVerticallCenter: true })).transform
    ).toBe("translateY(-50%)");
    expect(
      getCoordinates(el, media({ xCoordinate: 10, yCoordinate: 20 }))
    ).toMatchObject({
      left: "10px",
      top: "20px",
      position: "absolute",
    });
    expect(getCoordinates(el, media({ xCoordinate: 99999 })).left).toBe(
      "924px"
    );
    const random = getCoordinates(
      el,
      media({ randomCoordinates: true }),
      false
    );
    expect(random.position).toBe("absolute");
  });

  it("replaceEmotes / getEmojisSrcFromText / replaceBadges (строковые ветки)", () => {
    const parser = { parse: (t: string) => `P(${t})` } as never;
    expect(
      replaceEmotes({ text: "hi there", parser, newParser: parser })
    ).toBeTruthy();
    expect(
      replaceEmotes({ text: undefined, parser, newParser: parser })
    ).toBeUndefined();
    expect(getEmojisSrcFromText("a b", parser, parser)).toEqual([
      "P(a)",
      "P(b)",
    ]);
    expect(
      getEmojisSrcFromText(
        {
          message: "hello emote1 world",
          emoteSet: { emotes: [{ name: "emote1", imageUrl: "u1" }] },
        } as never,
        parser,
        parser
      )
    ).toContain("u1");
    expect(() => getEmojisSrcFromText({} as never, parser, parser)).toThrow();
    expect(
      replaceBadges([], { message: "hi", badges: [] } as never)
    ).toBeTruthy();
    expect(
      replaceBadges([], { message: "", badges: [] } as never)
    ).toBeUndefined();
  });
});
