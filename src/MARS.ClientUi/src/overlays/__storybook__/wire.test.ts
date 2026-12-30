import { describe, expect, it } from "vitest";

import { MediaAlertPriority, MediaType } from "@/shared/api";

import { prizeImages, storyMedia } from "./media";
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

const ISO_NOW = "2026-01-01T00:00:00.000Z";

describe("storybook wire fixtures", () => {
  it("twitchUser возвращает полный дефолтный набор полей", () => {
    expect(twitchUser()).toEqual({
      twitchId: "1001",
      userLogin: "viewer",
      displayName: "Viewer",
      profileImageUrl: prizeImages.frogs[0],
      chatColor: "#FF7F50",
      isModerator: false,
      isVip: false,
      isBroadcaster: false,
      followedAt: ISO_NOW,
      lastUpdated: ISO_NOW,
      createdAt: ISO_NOW,
      isInBlockList: false,
      isSimpleUser: true,
    });
  });

  it("twitchUser применяет override поверх дефолтов", () => {
    const user = twitchUser({
      displayName: "X",
      isModerator: true,
      isVip: true,
      isBroadcaster: true,
      isInBlockList: true,
      isSimpleUser: false,
      twitchId: "42",
      userLogin: "mod",
      chatColor: "#000000",
    });
    expect(user.displayName).toBe("X");
    expect(user.isModerator).toBe(true);
    expect(user.isVip).toBe(true);
    expect(user.isBroadcaster).toBe(true);
    expect(user.isInBlockList).toBe(true);
    expect(user.isSimpleUser).toBe(false);
    expect(user.twitchId).toBe("42");
    expect(user.userLogin).toBe("mod");
    expect(user.chatColor).toBe("#000000");
    expect(user.profileImageUrl).toBe(prizeImages.frogs[0]);
  });

  it("mediaInfo возвращает точный дефолтный контракт", () => {
    const media = mediaInfo();
    expect(media.id).toBe("media-Image");
    expect(media.textInfo).toEqual({
      text: "Сторибук",
      textColor: "#ffffff",
      keyWordsColor: "#ffd43b",
    });
    expect(media.fileInfo).toEqual({
      type: MediaType.Image,
      filePath: storyMedia.image1,
      isLocalFile: false,
      fileName: storyMedia.image1.split("/").pop(),
      extension: ".jpg",
      isFileNotConvertable: false,
    });
    expect(media.positionInfo).toEqual({
      isProportion: true,
      isResizeRequires: false,
      height: 720,
      width: 1280,
      isRotated: false,
      rotation: 0,
      xCoordinate: 0,
      yCoordinate: 0,
      randomCoordinates: false,
      isVerticallCenter: true,
      isHorizontalCenter: true,
      isUseOriginalWidthAndHeight: false,
    });
    expect(media.metaInfo).toEqual({
      twitchPointsCost: 0,
      vip: false,
      displayName: "Storybook media",
      isLooped: false,
      isFreezeRequired: false,
      duration: 7,
      priority: MediaAlertPriority.Normal,
      volume: 100,
      isEnabled: true,
      isVoiceActivationEnabled: true,
    });
    expect(media.stylesInfo).toEqual({
      isBorder: false,
      isShowLetterbox: false,
    });
  });

  it("mediaInfo строит fileName/extension и id по кастомным type/filePath", () => {
    const custom = mediaInfo({
      type: MediaType.Audio,
      filePath: "/media/song.mp3",
      text: "hi",
      duration: 3,
      priority: MediaAlertPriority.High,
    });
    expect(custom.id).toBe("media-Audio");
    expect(custom.fileInfo.type).toBe("Audio");
    expect(custom.fileInfo.filePath).toBe("/media/song.mp3");
    expect(custom.fileInfo.fileName).toBe("song.mp3");
    expect(custom.fileInfo.extension).toBe(".mp3");
    expect(custom.textInfo.text).toBe("hi");
    expect(custom.metaInfo.duration).toBe(3);
    expect(custom.metaInfo.priority).toBe("High");
  });

  it("mediaInfo обрабатывает путь без слэша и без расширения", () => {
    const bare = mediaInfo({ filePath: "plain" });
    expect(bare.fileInfo.fileName).toBe("plain");
    expect(bare.fileInfo.extension).toBe(".plain");

    const noExt = mediaInfo({ filePath: "dir/file" });
    expect(noExt.fileInfo.fileName).toBe("file");
    expect(noExt.fileInfo.extension).toBe(".dir/file");

    const empty = mediaInfo({ filePath: "" });
    expect(empty.fileInfo.fileName).toBe("");
    expect(empty.fileInfo.extension).toBe(".");
  });

  it("mediaInfo позволяет переопределить поля через rest", () => {
    const media = mediaInfo({ id: "custom-id", textColor: "#111111" } as never);
    expect(media.id).toBe("custom-id");
    expect(media.textInfo.text).toBe("Сторибук");
  });

  it("alertMedia оборачивает mediaInfo в MediaDto", () => {
    expect(alertMedia()).toEqual({
      media: {
        mediaInfo: mediaInfo(),
        uploadStartTime: ISO_NOW,
      },
    });

    const custom = alertMedia({
      type: MediaType.Video,
      filePath: "/clips/a.webm",
    });
    expect(custom.media.mediaInfo.fileInfo.type).toBe("Video");
    expect(custom.media.mediaInfo.fileInfo.fileName).toBe("a.webm");
    expect(custom.media.mediaInfo.fileInfo.extension).toBe(".webm");
    expect(custom.media.uploadStartTime).toBe(ISO_NOW);
  });

  it("frog возвращает полный набор полей и применяет override", () => {
    expect(frog()).toEqual({
      commonName: "Жаба-ага",
      russianName: "Жаба-ага",
      scientificName: "Rhinella marina",
      thumbnailUrl: prizeImages.frogs[0],
      lastOrder: ISO_NOW,
      orderCount: 3,
      pid: 1,
      whenAdded: ISO_NOW,
    });
    expect(frog({ commonName: "X", orderCount: 9, pid: 7 })).toMatchObject({
      commonName: "X",
      orderCount: 9,
      pid: 7,
      scientificName: "Rhinella marina",
    });
  });

  it("fumo возвращает полный набор полей и применяет override", () => {
    expect(fumo()).toEqual({
      character: "Cirno",
      characterTranslit: "Cirno",
      name: "Fumo Cirno",
      thumbnailUrl: prizeImages.fumos[0],
      lastOrder: ISO_NOW,
      mfcId: 1,
      orderCount: 2,
      rating: 4.8,
      ratingCount: 12,
      whenAdded: ISO_NOW,
    });
    expect(fumo({ character: "X", mfcId: 5, rating: 5 })).toMatchObject({
      character: "X",
      mfcId: 5,
      rating: 5,
      name: "Fumo Cirno",
    });
  });

  it("mikuModule возвращает полный набор полей и применяет override", () => {
    expect(mikuModule()).toEqual({
      title: "Miku Racing 2024",
      japaneseName: "ミク・レーシング",
      thumbnailUrl: prizeImages.miku[0],
      lastOrder: ISO_NOW,
      orderCount: 1,
      pageId: 1,
      whenAdded: ISO_NOW,
    });
    expect(mikuModule({ title: "X", pageId: 8 })).toMatchObject({
      title: "X",
      pageId: 8,
      japaneseName: "ミク・レーシング",
    });
  });

  it("waifu возвращает полный набор полей и применяет override", () => {
    expect(waifu()).toEqual({
      age: 18,
      imageUrl: prizeImages.waifus[0],
      isAdded: false,
      isMerged: false,
      isPrivated: false,
      lastOrder: ISO_NOW,
      name: "Хатсуне Мику",
      orderCount: 1,
      shikiId: "1",
      whenAdded: ISO_NOW,
    });
    expect(waifu({ name: "X", isAdded: true, isMerged: true })).toMatchObject({
      name: "X",
      isAdded: true,
      isMerged: true,
      isPrivated: false,
    });
  });

  it("husband возвращает полный набор полей и применяет override", () => {
    expect(husband()).toEqual({
      isPrivated: false,
      orderCount: 1,
      twitchId: "1001",
      whenOrdered: ISO_NOW,
      twitchUser: twitchUser(),
    });
    expect(husband({ isPrivated: true, twitchId: "1009" })).toMatchObject({
      isPrivated: true,
      twitchId: "1009",
      orderCount: 1,
    });
  });

  it("mikuTrack возвращает полный набор полей и применяет override", () => {
    expect(mikuTrack()).toEqual({
      artist: "Hatsune Miku",
      id: "track-1",
      number: 1,
      title: "World is Mine",
      url: storyMedia.audio1,
      thumbnailUrl: prizeImages.miku[0],
    });
    expect(mikuTrack({ id: "track-9", number: 9, title: "X" })).toMatchObject({
      id: "track-9",
      number: 9,
      title: "X",
      artist: "Hatsune Miku",
    });
  });

  it("mikuMonday возвращает полный набор полей и применяет override", () => {
    expect(mikuMonday()).toEqual({
      availableTracks: [
        mikuTrack(),
        mikuTrack({ id: "track-2", number: 2, title: "Senbonzakura" }),
      ],
      id: "alert-1",
      selectedTrack: mikuTrack(),
      skipAvailableTracksUpdate: false,
      twitchUser: twitchUser(),
    });
    expect(
      mikuMonday({ id: "alert-9", skipAvailableTracksUpdate: true })
    ).toMatchObject({
      id: "alert-9",
      skipAvailableTracksUpdate: true,
      availableTracks: [
        mikuTrack(),
        mikuTrack({ id: "track-2", number: 2, title: "Senbonzakura" }),
      ],
    });
  });

  it("gaoAlert возвращает полный набор полей и применяет override", () => {
    expect(gaoAlert()).toEqual({
      id: "gao-1",
      isJustText: false,
      justText: "Гао!",
      twitchUser: {
        viewCount: 0,
        createdAt: ISO_NOW,
        displayName: "Viewer",
        login: "viewer",
        profileImageUrl: prizeImages.frogs[0],
      },
    });
    expect(
      gaoAlert({ id: "gao-9", isJustText: true, justText: "X" })
    ).toMatchObject({
      id: "gao-9",
      isJustText: true,
      justText: "X",
    });
  });

  it("storyUsers содержит точные фикстуры normal/moderator/broadcaster", () => {
    expect(storyUsers.normal).toEqual(twitchUser());
    expect(storyUsers.moderator).toEqual(
      twitchUser({
        twitchId: "1002",
        userLogin: "moderator",
        displayName: "Moderator",
        isModerator: true,
        chatColor: "#51cf66",
      })
    );
    expect(storyUsers.broadcaster).toEqual(
      twitchUser({
        twitchId: "1003",
        userLogin: "streamer",
        displayName: "Streamer",
        isBroadcaster: true,
        chatColor: "#845ef7",
      })
    );
    expect(storyUsers.moderator.isModerator).toBe(true);
    expect(storyUsers.moderator.isBroadcaster).toBe(false);
    expect(storyUsers.broadcaster.isBroadcaster).toBe(true);
    expect(storyUsers.broadcaster.isModerator).toBe(false);
  });
});
