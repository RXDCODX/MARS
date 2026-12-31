import { describe, expect, it } from "vitest";

import {
  applySelectedFileToMediaInfo,
  buildMediaInfoFormData,
  createDefaultMediaInfo,
  formatMediaDuration,
  formatMediaRewardId,
  getMediaFileBaseName,
  getMediaFileTypeByExtension,
  resolveMediaDisplayName,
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

const withFiles = (displayName: string, fileName: string, filePath: string) => {
  const base = createDefaultMediaInfo();
  return {
    ...base,
    metaInfo: { ...base.metaInfo, displayName },
    fileInfo: {
      ...base.fileInfo,
      fileName,
      filePath,
    },
  };
};

describe("mediaInfoPageHelpers display name", () => {
  it("использует trimmed displayName, если он не пустой", () => {
    const item = withFiles("  Мой алерт  ", "clip.mp4", "/media/clip.mp4");
    expect(resolveMediaDisplayName(item)).toBe("Мой алерт");
  });

  it("whitespace-only displayName считается пустым", () => {
    const item = withFiles(" ".repeat(3), "clip.mp4", "/media/clip.mp4");
    expect(resolveMediaDisplayName(item)).toBe("clip.mp4");
  });

  it("берёт последний сегмент вложенного пути, сохраняя расширение", () => {
    const item = withFiles("", "", String.raw`Alerts\dante\данте_ого.webm`);
    const baseName = getMediaFileBaseName(item);
    expect(baseName).toBe("данте_ого.webm");
    expect(resolveMediaDisplayName(item)).toBe("данте_ого.webm");

    const posix = withFiles("", "folder/sub/pic.png", "/ignored/path.png");
    expect(resolveMediaDisplayName(posix)).toBe("pic.png");
  });

  it("fileName важнее filePath, но пустой fileName уступает filePath", () => {
    expect(
      resolveMediaDisplayName(
        withFiles("", " ".repeat(2), String.raw`Alerts\dante\данте_ого.webm`)
      )
    ).toBe("данте_ого.webm");
    expect(
      resolveMediaDisplayName(
        withFiles("", "clip.mp4", String.raw`Alerts\dante\другое.webm`)
      )
    ).toBe("clip.mp4");
  });

  it("пустые имя и пути дают «Без названия»", () => {
    const item = withFiles("", "", "");
    expect(getMediaFileBaseName(item)).toBe("");
    expect(resolveMediaDisplayName(item)).toBe("Без названия");
    const blankItem = withFiles("", " ".repeat(3), " ".repeat(2));
    expect(getMediaFileBaseName(blankItem)).toBe("");
  });
});
