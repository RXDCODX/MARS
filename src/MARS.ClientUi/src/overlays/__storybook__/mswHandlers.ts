import { http, HttpResponse } from "msw";

import { prizeImages, storyMedia } from "./media";

/**
 * Ответ каталога призов в форме `OperationResult<RoulettePrize[]>`.
 */
function prizeCatalog(images: readonly string[], names: readonly string[]) {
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

/**
 * Моки REST, которые нужны стори оверлеев.
 *
 * Каталоги призов (`/api/WaifuRoll/prizes/*`) отдают настоящие картинки из
 * репозитория, а прокси картинок и поток аудио возвращают байты локальных
 * сэмплов. Так рулетка призов и звуковые алерты показывают реальный контент без
 * бэкенда.
 */
export const storybookHandlers = [
  http.get("/api/WaifuRoll/prizes/frogs", () =>
    prizeCatalog(prizeImages.frogs, ["Жаба-ага", "Жаба-помидор", "Жаба-бык"])
  ),
  http.get("/api/WaifuRoll/prizes/fumos", () =>
    prizeCatalog(prizeImages.fumos, ["Cirno", "Reimu", "Marisa"])
  ),
  http.get("/api/WaifuRoll/prizes/miku", () =>
    prizeCatalog(prizeImages.miku, ["Racing", "Ribbon", "Snow"])
  ),
  http.get("/api/WaifuRoll/prizes/waifus", () =>
    prizeCatalog(prizeImages.waifus, [
      "Хатсуне Мику",
      "Кагаминэ Рин",
      "Мэгурин",
    ])
  ),
  http.get("/api/WaifuRoll/images/proxy", ({ request }) =>
    binaryResponse(new URL(request.url).searchParams.get("url"), "image/jpeg")
  ),
  http.get("/api/WaifuRoll/audios/:audioId/stream", () =>
    binaryResponse(storyMedia.audio1, "audio/mpeg")
  ),
];
