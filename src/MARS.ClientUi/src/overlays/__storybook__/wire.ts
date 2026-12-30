import {
  type ApiMediaInfo,
  type Frog,
  type Fumo,
  type GaoAlertDto,
  type Husband,
  MediaAlertPriority,
  type MediaDto,
  MediaType,
  type MikuModule,
  type MikuMondayDto,
  type MikuTrackDto,
  type TwitchUser as ContractTwitchUser,
  type Waifu,
} from "@/shared/api";

import { prizeImages, storyMedia } from "./media";

// Хаб-схема TwitchUser из MARS.Shared.Kernel не содержит флагов роли,
// которые нужны стори-фикстурам для оверлеев; остальные поля совпадают.
type TwitchUser = ContractTwitchUser & {
  isBroadcaster?: boolean;
  isSimpleUser?: boolean;
};

/**
 * Сборщики фикстур для стори оверлеев.
 *
 * Формы повторяют контракты хаба, а не выдуманные поля: стори обязаны ломаться
 * на том же месте, что и приложение, если сервер перестанет присылать поле.
 */

const ISO_NOW = "2026-01-01T00:00:00.000Z";

export function twitchUser(overrides: Partial<TwitchUser> = {}): TwitchUser {
  return {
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
    ...overrides,
  };
}

export function mediaInfo(
  overrides: Partial<ApiMediaInfo> & {
    type?: MediaType;
    filePath?: string;
    text?: string;
    duration?: number;
    priority?: MediaAlertPriority;
  } = {}
): ApiMediaInfo {
  const {
    type = MediaType.Image,
    filePath = storyMedia.image1,
    text = "Сторибук",
    duration = 7,
    priority = MediaAlertPriority.Normal,
    ...rest
  } = overrides;

  return {
    id: `media-${type}`,
    textInfo: { text, textColor: "#ffffff", keyWordsColor: "#ffd43b" },
    fileInfo: {
      type,
      filePath,
      isLocalFile: false,
      fileName: filePath.split("/").pop() ?? "file",
      extension: `.${filePath.split(".").pop() ?? "png"}`,
      isFileNotConvertable: false,
    },
    positionInfo: {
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
    },
    metaInfo: {
      twitchPointsCost: 0,
      vip: false,
      displayName: "Storybook media",
      isLooped: false,
      isFreezeRequired: false,
      duration,
      priority,
      volume: 100,
      isEnabled: true,
      isVoiceActivationEnabled: true,
    },
    stylesInfo: { isBorder: false, isShowLetterbox: false },
    ...rest,
  };
}

export function alertMedia(overrides: Parameters<typeof mediaInfo>[0] = {}): {
  media: MediaDto;
} {
  return {
    media: {
      mediaInfo: mediaInfo(overrides),
      uploadStartTime: ISO_NOW,
    },
  };
}

export function frog(overrides: Partial<Frog> = {}): Frog {
  return {
    commonName: "Жаба-ага",
    russianName: "Жаба-ага",
    scientificName: "Rhinella marina",
    thumbnailUrl: prizeImages.frogs[0],
    lastOrder: ISO_NOW,
    orderCount: 3,
    pid: 1,
    whenAdded: ISO_NOW,
    ...overrides,
  };
}

export function fumo(overrides: Partial<Fumo> = {}): Fumo {
  return {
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
    ...overrides,
  };
}

export function mikuModule(overrides: Partial<MikuModule> = {}): MikuModule {
  return {
    title: "Miku Racing 2024",
    japaneseName: "ミク・レーシング",
    thumbnailUrl: prizeImages.miku[0],
    lastOrder: ISO_NOW,
    orderCount: 1,
    pageId: 1,
    whenAdded: ISO_NOW,
    ...overrides,
  };
}

export function waifu(overrides: Partial<Waifu> = {}): Waifu {
  return {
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
    ...overrides,
  };
}

export function husband(overrides: Partial<Husband> = {}): Husband {
  return {
    isPrivated: false,
    orderCount: 1,
    twitchId: "1001",
    whenOrdered: ISO_NOW,
    twitchUser: twitchUser(),
    ...overrides,
  };
}

export function mikuTrack(overrides: Partial<MikuTrackDto> = {}): MikuTrackDto {
  return {
    artist: "Hatsune Miku",
    id: "track-1",
    number: 1,
    title: "World is Mine",
    url: storyMedia.audio1,
    thumbnailUrl: prizeImages.miku[0],
    ...overrides,
  };
}

export function mikuMonday(
  overrides: Partial<MikuMondayDto> = {}
): MikuMondayDto {
  return {
    availableTracks: [
      mikuTrack(),
      mikuTrack({ id: "track-2", number: 2, title: "Senbonzakura" }),
    ],
    id: "alert-1",
    selectedTrack: mikuTrack(),
    skipAvailableTracksUpdate: false,
    twitchUser: twitchUser(),
    ...overrides,
  };
}

export function gaoAlert(overrides: Partial<GaoAlertDto> = {}): GaoAlertDto {
  return {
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
    ...overrides,
  };
}

export const storyUsers = {
  normal: twitchUser(),
  moderator: twitchUser({
    twitchId: "1002",
    userLogin: "moderator",
    displayName: "Moderator",
    isModerator: true,
    chatColor: "#51cf66",
  }),
  broadcaster: twitchUser({
    twitchId: "1003",
    userLogin: "streamer",
    displayName: "Streamer",
    isBroadcaster: true,
    chatColor: "#845ef7",
  }),
} as const;
