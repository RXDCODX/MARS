import bttvLuL from "./media/emotes/bttv-lul.webp?inline";
import ffzYooHoo from "./media/emotes/ffz-yoohoo.png?inline";
import sevenTvOkayeg from "./media/emotes/7tv-okayeg.webp?inline";
import twitchKappa from "./media/emotes/twitch-kappa.png?inline";

export interface StoryEmote {
  provider: string;
  scope: string;
  emoteId: string;
  name: string;
  flags: number;
  animated: boolean;
  zeroWidth: boolean;
  width: number | null;
  height: number | null;
  imageUrl: string;
  assetUrl: string;
  contentType: string;
}

/**
 * Образцы эмодзи всех провайдеров для Storybook-мока каталога.
 *
 * Картинки — настоящие файлы из медиа-каталога проекта, встроенные через
 * `?inline`, поэтому опубликованный Storybook работает без бэкенда и сети.
 */
export const storyEmotes: readonly StoryEmote[] = [
  {
    provider: "7tv",
    scope: "channel",
    emoteId: "01EZPFKAH8000FNWX000ADZW5H",
    name: "Okayeg",
    flags: 0,
    animated: false,
    zeroWidth: false,
    width: 128,
    height: 128,
    imageUrl: "/api/Twitch/emotes/7tv/channel/01EZPFKAH8000FNWX000ADZW5H/image",
    assetUrl: sevenTvOkayeg,
    contentType: "image/webp",
  },
  {
    provider: "bttv",
    scope: "global",
    emoteId: "567b00c61ddbe1786688a633",
    name: "LuL",
    flags: 0,
    animated: false,
    zeroWidth: false,
    width: null,
    height: null,
    imageUrl: "/api/Twitch/emotes/bttv/global/567b00c61ddbe1786688a633/image",
    assetUrl: bttvLuL,
    contentType: "image/webp",
  },
  {
    provider: "ffz",
    scope: "global",
    emoteId: "6",
    name: "YooHoo",
    flags: 0,
    animated: false,
    zeroWidth: false,
    width: 28,
    height: 34,
    imageUrl: "/api/Twitch/emotes/ffz/global/6/image",
    assetUrl: ffzYooHoo,
    contentType: "image/png",
  },
  {
    provider: "twitch",
    scope: "global",
    emoteId: "25",
    name: "Kappa",
    flags: 0,
    animated: false,
    zeroWidth: false,
    width: null,
    height: null,
    imageUrl: "/api/Twitch/emotes/twitch/global/25/image",
    assetUrl: twitchKappa,
    contentType: "image/png",
  },
];

export const storyEmoteCatalog = storyEmotes.map(
  ({ assetUrl: _assetUrl, contentType: _contentType, ...entry }) => entry
);

export function findStoryEmote(
  provider: string,
  scope: string,
  emoteId: string
): StoryEmote | undefined {
  return storyEmotes.find(
    emote =>
      emote.provider === provider &&
      emote.scope === scope &&
      emote.emoteId === emoteId
  );
}
