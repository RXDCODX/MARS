import { afterEach, describe, expect, it, vi } from "vitest";

import {
  getPeelBackMaskStyle,
  snapshotSvgMask,
  snapshotVisualMask,
} from "./peelBackMask";

const placeInPeelRoot = <Element_ extends HTMLElement>(element: Element_) => {
  const root = document.createElement("div");
  root.dataset.peelRoot = "";
  root.append(element);
  document.body.append(root);
  Object.defineProperties(element, {
    offsetWidth: { value: 120, configurable: true },
    offsetHeight: { value: 80, configurable: true },
    offsetLeft: { value: 15, configurable: true },
    offsetTop: { value: 25, configurable: true },
  });
  return element;
};

afterEach(() => {
  document.body.replaceChildren();
  vi.restoreAllMocks();
});

describe("snapshotVisualMask", () => {
  it("снимает картинку в PNG-маску и сохраняет геометрию относительно peel-root", () => {
    const img = placeInPeelRoot(document.createElement("img"));
    const drawImage = vi.fn();
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({
      drawImage,
    } as never);
    vi.spyOn(HTMLCanvasElement.prototype, "toDataURL").mockReturnValue(
      "data:image/png;base64,ALPHA"
    );

    expect(snapshotVisualMask(img)).toEqual({
      source: "data:image/png;base64,ALPHA",
      left: 15,
      top: 25,
      width: 120,
      height: 80,
    });
    expect(drawImage).toHaveBeenCalledWith(img, 0, 0, 120, 80);
  });

  it("уменьшает canvas маски для больших медиа, сохраняя геометрию маски", () => {
    const img = placeInPeelRoot(document.createElement("img"));
    Object.defineProperties(img, {
      offsetWidth: { value: 1280, configurable: true },
      offsetHeight: { value: 720, configurable: true },
    });
    const drawImage = vi.fn();
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({
      drawImage,
    } as never);
    vi.spyOn(HTMLCanvasElement.prototype, "toDataURL").mockReturnValue(
      "data:image/png;base64,BIG"
    );

    expect(snapshotVisualMask(img)).toMatchObject({
      width: 1280,
      height: 720,
    });
    expect(drawImage).toHaveBeenCalledWith(img, 0, 0, 512, 288);
  });

  it("возвращает undefined для нулевого размера и tainted canvas", () => {
    const empty = document.createElement("img");
    expect(snapshotVisualMask(empty)).toBeUndefined();
    expect(snapshotVisualMask(undefined)).toBeUndefined();

    const videoWithoutFrame = placeInPeelRoot(document.createElement("video"));
    Object.defineProperties(videoWithoutFrame, {
      readyState: { value: 0, configurable: true },
    });
    expect(snapshotVisualMask(videoWithoutFrame)).toBeUndefined();

    const img = placeInPeelRoot(document.createElement("img"));
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({
      drawImage: vi.fn(),
    } as never);
    vi.spyOn(HTMLCanvasElement.prototype, "toDataURL").mockImplementation(
      () => {
        throw new Error("tainted");
      }
    );

    expect(snapshotVisualMask(img)).toBeUndefined();
  });
});

describe("snapshotSvgMask", () => {
  it("берёт SVG-снимок плеера и кодирует его в data URL", () => {
    const svg = "<svg xmlns='http://www.w3.org/2000/svg'></svg>";
    const player = placeInPeelRoot(document.createElement("div"));
    Object.assign(player, { snapshot: vi.fn(() => svg) });

    const mask = snapshotSvgMask(player);

    expect(mask).toEqual({
      source: `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`,
      left: 15,
      top: 25,
      width: 120,
      height: 80,
    });
    expect(
      (player as unknown as { snapshot: ReturnType<typeof vi.fn> }).snapshot
    ).toHaveBeenCalledWith(false);
  });

  it("возвращает undefined без snapshot, при исключении и не-SVG ответе", () => {
    expect(snapshotSvgMask(undefined)).toBeUndefined();
    const withoutSnapshot = placeInPeelRoot(document.createElement("div"));
    expect(snapshotSvgMask(withoutSnapshot)).toBeUndefined();

    const throwing = placeInPeelRoot(document.createElement("div"));
    Object.assign(throwing, {
      snapshot: vi.fn(() => {
        throw new Error("not loaded");
      }),
    });
    expect(snapshotSvgMask(throwing)).toBeUndefined();

    const invalid = placeInPeelRoot(document.createElement("div"));
    Object.assign(invalid, { snapshot: vi.fn(() => "null") });
    expect(snapshotSvgMask(invalid)).toBeUndefined();
  });
});

describe("getPeelBackMaskStyle", () => {
  it("без маски возвращает undefined — изнанка остаётся прямоугольной", () => {
    expect(getPeelBackMaskStyle(undefined)).toBeUndefined();
  });

  it("масштабирует и позиционирует маску по боксу медиа без повтора", () => {
    expect(
      getPeelBackMaskStyle({
        source: "data:image/png;base64,ALPHA",
        left: 15,
        top: 25,
        width: 120,
        height: 80,
      })
    ).toMatchObject({
      maskImage: 'url("data:image/png;base64,ALPHA")',
      WebkitMaskImage: 'url("data:image/png;base64,ALPHA")',
      maskRepeat: "no-repeat",
      WebkitMaskRepeat: "no-repeat",
      maskSize: "120px 80px",
      WebkitMaskSize: "120px 80px",
      maskPosition: "15px 25px",
      WebkitMaskPosition: "15px 25px",
      maskMode: "alpha",
    });
  });
});
