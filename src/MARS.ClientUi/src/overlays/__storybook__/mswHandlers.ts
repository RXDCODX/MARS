import { http, HttpResponse } from "msw";

import { findStoryEmote, storyEmoteCatalog } from "./emotes";
import { STORY_COLORS, STORY_NAMES } from "./fixtures";
import { prizeImages, storyMedia } from "./media";

/**
 * Ответ каталога призов в форме `OperationResult<RoulettePrize[]>`.
 */
export function prizeCatalog(
  images: readonly string[],
  names: readonly string[]
) {
  return HttpResponse.json({
    success: true,
    result: images.map((image, index) => ({
      id: `${index + 1}`,
      image,
      text: names[index] ?? `Приз ${index + 1}`,
    })),
  });
}

async function binaryResponse(url: string | null, fallbackType: string) {
  if (url === null || url.length === 0) {
    return new HttpResponse(null, { status: 400 });
  }

  const response = await fetch(url);

  if (!response.ok) {
    return new HttpResponse(null, { status: response.status });
  }

  return new HttpResponse(await response.arrayBuffer(), {
    headers: {
      "Content-Type": response.headers.get("Content-Type") ?? fallbackType,
    },
  });
}

const ISO_NOW = "2026-01-01T00:00:00.000Z";

const AVATARS = [
  ...prizeImages.frogs,
  ...prizeImages.fumos,
  ...prizeImages.miku,
  ...prizeImages.waifus,
];

function follower(index: number, role: "moderator" | "vip" | "viewer") {
  const name = STORY_NAMES[index % STORY_NAMES.length];

  return {
    userId: String(10_000 + index),
    twitchUser: {
      twitchId: String(10_000 + index),
      userLogin: name.toLowerCase(),
      displayName: name,
      profileImageUrl: AVATARS[index % AVATARS.length],
      chatColor: STORY_COLORS[index % STORY_COLORS.length],
      isModerator: role === "moderator",
      isVip: role === "vip",
      isBroadcaster: false,
      followedAt: ISO_NOW,
      lastUpdated: ISO_NOW,
      createdAt: ISO_NOW,
      isInBlockList: false,
      isSimpleUser: role === "viewer",
    },
  };
}

const CREDITS_FOLLOWERS = Array.from({ length: 20 }, (_, index) => {
  if (index < 3) {
    return follower(index + 1, "moderator");
  }

  if (index < 7) {
    return follower(index + 1, "vip");
  }

  return follower(index + 1, "viewer");
});

const STREAMER = {
  ...follower(0, "viewer").twitchUser,
  twitchId: "1",
  userLogin: "rxdcodx",
  displayName: "RXDCODX",
  isBroadcaster: true,
};

/**
 * Моки REST, которые нужны стори оверлеев.
 *
 * Каталоги призов (`/api/WaifuRoll/prizes/*`) отдают настоящие картинки из
 * репозитория, прокси картинок и поток аудио — байты локальных сэмплов, а
 * титры получают список зрителей и стримера. Шаблоны начинаются с wildcard-префикса:
 * на GitHub Pages сайт живёт под `/MARS/`, и MSW-воркер с этой областью не
 * перехватывает запросы к корню домена.
 */
export const storybookHandlers = [
  http.get("*/api/WaifuRoll/prizes/frogs", () =>
    prizeCatalog(prizeImages.frogs, ["Жаба-ага", "Жаба-помидор", "Жаба-бык"])
  ),
  http.get("*/api/WaifuRoll/prizes/fumos", () =>
    prizeCatalog(prizeImages.fumos, ["Cirno", "Reimu", "Marisa"])
  ),
  http.get("*/api/WaifuRoll/prizes/miku", () =>
    prizeCatalog(prizeImages.miku, ["Racing", "Ribbon", "Snow"])
  ),
  http.get("*/api/WaifuRoll/prizes/waifus", () =>
    prizeCatalog(prizeImages.waifus, [
      "Хатсуне Мику",
      "Кагаминэ Рин",
      "Мэгурин",
    ])
  ),
  http.get("*/api/WaifuRoll/images/proxy", ({ request }) =>
    binaryResponse(new URL(request.url).searchParams.get("url"), "image/jpeg")
  ),
  http.get("*/api/WaifuRoll/audios/:audioId/stream", () =>
    binaryResponse(storyMedia.audio1, "audio/mpeg")
  ),
  http.get("*/api/RxdcodxViewers/all", () =>
    HttpResponse.json({ success: true, result: CREDITS_FOLLOWERS })
  ),
  // В Storybook бэкенда нет: отдаём образцы эмодзи всех провайдеров, чтобы
  // оверлеи и страница автосообщений рендерили настоящие картинки.
  http.get("*/api/Twitch/emotes", () =>
    HttpResponse.json({ success: true, result: storyEmoteCatalog })
  ),
  http.get(
    "*/api/Twitch/emotes/:provider/:scope/:emoteId/image",
    ({ params }) => {
      const emote = findStoryEmote(
        String(params.provider),
        String(params.scope),
        String(params.emoteId)
      );

      if (emote === undefined) {
        return new HttpResponse(null, { status: 404 });
      }

      return binaryResponse(emote.assetUrl, emote.contentType);
    }
  ),
  http.get("*/api/TwitchUsers/streamer", () =>
    HttpResponse.json({ success: true, result: STREAMER })
  ),
  // Темы SoundRequest живут в ConstantOverride. В Storybook бэкенда нет:
  // отвечаем «переопределение не найдено». Для клиента это штатное отсутствие
  // значения — он молча остаётся на localStorage и не пишет ошибку в консоль.
  http.get("*/api/ConstantOverride/:key", ({ params }) =>
    HttpResponse.json({
      success: false,
      message: `Переопределение для ключа '${String(params.key)}' не найдено`,
    })
  ),
  http.post("*/api/ConstantOverride", () =>
    HttpResponse.json({ success: true })
  ),
];
