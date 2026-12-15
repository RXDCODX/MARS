import { describe, expect, it } from "vitest";

import {
  alertMedia,
  frog,
  fumo,
  gaoAlert,
  husband,
  mediaInfo,
  mikuModule,
  mikuMonday,
  mikuTrack,
  storyUsers,
  twitchUser,
  waifu,
} from "./wire";

describe("storybook wire fixtures", () => {
  it("twitchUser с дефолтами и override", () => {
    const user = twitchUser();
    expect(user.twitchId).toBe("1001");
    expect(user.displayName).toBe("Viewer");
    expect(twitchUser({ displayName: "X" }).displayName).toBe("X");
  });

  it("mediaInfo дефолты и кастомный тип/файл", () => {
    const media = mediaInfo();
    expect(media.fileInfo.fileName).toBeTruthy();
    expect(media.metaInfo.duration).toBe(7);

    const custom = mediaInfo({
      type: "Audio" as never,
      filePath: "/media/song.mp3",
      text: "hi",
      duration: 3,
    });
    expect(custom.fileInfo.type).toBe("Audio");
    expect(custom.fileInfo.fileName).toBe("song.mp3");
    expect(custom.fileInfo.extension).toBe(".mp3");
    expect(custom.textInfo.text).toBe("hi");
    expect(custom.metaInfo.duration).toBe(3);
  });

  it("alertMedia оборачивает mediaInfo в MediaDto", () => {
    const dto = alertMedia();
    expect(dto.media).toBeTruthy();
    expect(dto.media.mediaInfo.fileInfo).toBeTruthy();
    expect(dto.media.uploadStartTime).toBeTruthy();
  });

  it("frog/fumo/mikuModule/waifu/husband/mikuTrack/mikuMonday/gaoAlert строят фикстуры", () => {
    expect(frog().commonName).toBeTruthy();
    expect(frog({ commonName: "X" }).commonName).toBe("X");
    expect(fumo()).toBeTruthy();
    expect(mikuModule()).toBeTruthy();
    expect(waifu().name).toBeTruthy();
    expect(husband()).toBeTruthy();
    expect(mikuTrack().title).toBeTruthy();
    expect(mikuMonday()).toBeTruthy();
    expect(gaoAlert().id).toBeTruthy();
  });

  it("storyUsers содержит именованные фикстуры", () => {
    const values = Object.values(storyUsers);
    expect(values.length).toBeGreaterThan(0);
    for (const user of values) {
      expect(user.displayName).toBeTruthy();
    }
  });
});
