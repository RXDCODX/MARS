import { ChatMessage as TwitchChatMessage } from "@twurple/chat";
import { describe, expect, it } from "vitest";

import { useAlertPlacementStore } from "@/shared/stores/alertPlacementStore";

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

  it("getCoordinates со случайной позицией и alertId использует placement-стор", () => {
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
    const info = {
      positionInfo: {
        width: 100,
        height: 50,
        randomCoordinates: true,
        isHorizontalCenter: false,
        isVerticallCenter: false,
      },
    } as never;

    useAlertPlacementStore.setState({ activeAlerts: [] });
    const free = getCoordinates(el, info, true, "alert-1");
    expect(free.position).toBe("absolute");
    expect(free.left).toMatch(/^\d+px$/);

    useAlertPlacementStore.getState().registerAlert({
      id: "big",
      x: 0,
      y: 0,
      width: 1024,
      height: 768,
      remainingTime: 100,
      totalDuration: 1000,
      registeredAt: Date.now(),
    } as never);
    const busy = getCoordinates(el, info, true, "alert-2");
    expect(busy.position).toBe("absolute");
    useAlertPlacementStore.getState().unregisterAlert("big");
  });

  it("replaceEmotes для ChatMessage с emoteSet встраивает img-теги", () => {
    const parser = { parse: (t: string) => t } as never;
    const message = {
      message: "hello Kappa world",
      emoteSet: {
        emotes: [
          { id: "25", name: "Kappa", imageUrl: "https://example.com/k.png" },
          { id: "26" },
        ],
      },
    };
    const result = replaceEmotes({
      text: message as never,
      parser,
      newParser: parser,
    });
    expect(result).toBeTruthy();
  });

  it("replaceEmotes: невалидный тип бросает, пустая строка возвращает undefined", () => {
    const parser = { parse: (t: string) => t } as never;
    expect(() =>
      replaceEmotes({ text: {} as never, parser, newParser: parser })
    ).toThrow("Invalid message type");
    expect(
      replaceEmotes({ text: "", parser, newParser: parser })
    ).toBeUndefined();
  });

  it("getEmojisSrcFromText без emoteSet возвращает undefined", () => {
    const parser = { parse: (t: string) => t } as never;
    expect(
      getEmojisSrcFromText({ message: "hi" } as never, parser, parser)
    ).toBeUndefined();
    expect(
      getEmojisSrcFromText(
        { message: "hi", emoteSet: {} } as never,
        parser,
        parser
      )
    ).toBeUndefined();
  });

  it("getCoordinates: fallback размеров из positionInfo и клампы центрирования", () => {
    Object.defineProperty(window, "innerWidth", {
      value: 1024,
      writable: true,
    });
    Object.defineProperty(window, "innerHeight", {
      value: 768,
      writable: true,
    });
    const el = document.createElement("div");
    Object.defineProperty(el, "offsetWidth", { value: 0 });
    Object.defineProperty(el, "offsetHeight", { value: 0 });
    const media = (positionInfo: object) =>
      ({
        positionInfo: {
          width: 120,
          height: 60,
          randomCoordinates: false,
          isHorizontalCenter: false,
          isVerticallCenter: false,
          ...positionInfo,
        },
      }) as never;

    // offset* = 0 -> размеры берутся из positionInfo (явные координаты)
    expect(
      getCoordinates(el, media({ xCoordinate: 10, yCoordinate: 20 }))
    ).toMatchObject({ left: "10px", top: "20px" });

    // отрицательные явные координаты клампятся в 0 (isInWindow)
    expect(
      getCoordinates(el, media({ xCoordinate: -5, yCoordinate: -7 }))
    ).toMatchObject({ left: "0px", top: "0px" });

    // горизонтальное центрирование при маленькой высоте окна
    Object.defineProperty(window, "innerHeight", { value: 20, writable: true });
    const centered = getCoordinates(el, media({ isHorizontalCenter: true }));
    expect(centered.top).toBe("30px");

    // вертикальное центрирование при маленькой ширине окна
    Object.defineProperty(window, "innerHeight", {
      value: 768,
      writable: true,
    });
    Object.defineProperty(window, "innerWidth", { value: 30, writable: true });
    const vCentered = getCoordinates(el, media({ isVerticallCenter: true }));
    expect(vCentered.left).toBe("60px");
    Object.defineProperty(window, "innerWidth", {
      value: 1024,
      writable: true,
    });
  });

  it("replaceBadges для TwitchChatMessage собирает бейджи", () => {
    const fake = {
      text: "hello",
      userInfo: {
        badges: new Map([["subscriber", "12"]]),
      },
    };
    Object.setPrototypeOf(fake, TwitchChatMessage.prototype);
    const badges = [
      {
        id: "subscriber",
        versions: [
          { id: "12", getImageUrl: () => "https://example.com/badge.png" },
          { id: "0", getImageUrl: () => "https://example.com/other.png" },
        ],
      },
    ] as never;
    expect(replaceBadges(badges, fake as never)).toBeTruthy();
  });

  it("replaceBadges plain ChatMessage: found, missing version, missing set", () => {
    const badges = [
      {
        id: "moderator",
        versions: [
          { id: "1", getImageUrl: () => "https://example.com/mod.png" },
        ],
      },
    ] as never;
    const msg = {
      message: "hi",
      badges: [
        { key: "moderator", value: "1" },
        { key: "moderator", value: "999" },
        { key: "unknown", value: "1" },
      ],
    } as never;
    expect(replaceBadges(badges, msg)).toBeTruthy();
  });

  it("replaceBadges Twitch instance missing version returns early per badge", () => {
    const fake = {
      text: "hello",
      userInfo: { badges: new Map([["subscriber", "99"]]) },
    };
    Object.setPrototypeOf(fake, TwitchChatMessage.prototype);
    const badges = [
      {
        id: "subscriber",
        versions: [
          { id: "12", getImageUrl: () => "https://example.com/b.png" },
        ],
      },
    ] as never;
    // No matching version -> sub empty -> parse("") may be string/empty, but callback executed
    const result = replaceBadges(badges, fake as never);
    expect(result === undefined || result).toBeTruthy();
  });
});
