import { describe, expect, it } from "vitest";

import {
  applySelectedFileToMediaInfo,
  buildMediaInfoFormData,
  createDefaultMediaInfo,
  formatMediaDuration,
  formatMediaRewardId,
  getMediaFileTypeByExtension,
  updateMediaInfoValue,
} from "./mediaInfoPageHelpers";

describe("mediaInfoPageHelpers buildMediaInfoFormData", () => {
  it("без файла добавляет только alertJson", () => {
    const alert = createDefaultMediaInfo();
    const fd = buildMediaInfoFormData(alert);
    expect(fd.get("alertJson")).toBe(JSON.stringify(alert));
    expect(fd.get("file")).toBeNull();
    expect(buildMediaInfoFormData(alert, null).get("file")).toBeNull();
  });

  it("с файлом добавляет file", () => {
    const alert = createDefaultMediaInfo();
    const file = new File(["x"], "a.png", { type: "image/png" });
    const fd = buildMediaInfoFormData(alert, file);
    const got = fd.get("file") as File;
    expect(got.name).toBe("a.png");
  });

  it("getMediaFileTypeByExtension по расширениям", () => {
    expect(getMediaFileTypeByExtension(".PNG")).toBeTruthy();
    expect(getMediaFileTypeByExtension(".gif")).toBeTruthy();
    expect(getMediaFileTypeByExtension(".mp3")).toBeTruthy();
    expect(getMediaFileTypeByExtension(".mp4")).toBeTruthy();
    expect(getMediaFileTypeByExtension(".tgs")).toBeTruthy();
    expect(getMediaFileTypeByExtension(".xyz")).toBeTruthy();
    expect(getMediaFileTypeByExtension("")).toBeTruthy();
  });

  it("applySelectedFileToMediaInfo и updateMediaInfoValue", () => {
    const base = createDefaultMediaInfo();
    const file = new File(["x"], "pic.JPG", { type: "image/jpeg" });
    const next = applySelectedFileToMediaInfo(base, file);
    expect(next.fileInfo.fileName).toBe("pic.JPG");
    expect(next.fileInfo.extension).toBe(".jpg");
    const noExt = applySelectedFileToMediaInfo(base, new File(["x"], "noext"));
    expect(noExt.fileInfo.extension).toBe("");
    const updated = updateMediaInfoValue(base, "metaInfo.displayName", "Имя");
    expect(updated.metaInfo.displayName).toBe("Имя");
  });

  it("createDefaultMediaInfo включает голосовую активацию", () => {
    expect(createDefaultMediaInfo().metaInfo.isVoiceActivationEnabled).toBe(
      true
    );
  });

  it("format helpers", () => {
    expect(formatMediaDuration(30)).toContain("30");
    expect(formatMediaDuration(125)).toContain("2");
    expect(formatMediaRewardId()).toBeTruthy();
    expect(formatMediaRewardId("12345678abcdef")).toContain("…");
  });
});
