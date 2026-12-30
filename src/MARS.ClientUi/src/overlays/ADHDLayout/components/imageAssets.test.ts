import { describe, expect, it } from "vitest";

import {
  dataAssets,
  getAssetPath,
  getDataPath,
  getImagePath,
  getVideoPath,
  imageAssets,
  videoAssets,
} from "./imageAssets";

describe("imageAssets getAssetPath", () => {
  it("data/image/video ветки для известных и неизвестных имён", () => {
    expect(getAssetPath("owl", "data")).toBe(dataAssets.owl);
    expect(getAssetPath("catisa", "image")).toBe(imageAssets.catisa);
    expect(getAssetPath("gta", "video")).toBe(videoAssets.gta);
    expect(getAssetPath("unknownData", "data")).toContain("unknownData");
    expect(getAssetPath("unknownImg", "image")).toContain("unknownImg");
    expect(getAssetPath("unknownVid", "video")).toContain("unknownVid");
  });

  it("default ветка для неизвестного типа", () => {
    expect(getAssetPath("thing", "other" as never)).toBe("../content/thing");
  });

  it("прямые геттеры", () => {
    expect(getDataPath("owl")).toBe(dataAssets.owl);
    expect(getImagePath("email")).toBe(imageAssets.email);
    expect(getVideoPath("fitness")).toBe(videoAssets.fitness);
    expect(getVideoPath("explosion")).toBe(videoAssets.explosion);
    expect(getImagePath("nope" as never)).toContain("nope");
    expect(getVideoPath("nope" as never)).toContain("nope");
    expect(getDataPath("nope" as never)).toContain("nope");
  });
});
