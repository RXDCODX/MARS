import audio1 from "./media/alerts/audio-1.mp3";
import image1 from "./media/alerts/image-1.jpg";
import image2 from "./media/alerts/image-2.jpg";
import video1 from "./media/alerts/video-1.webm";
import video2 from "./media/alerts/video-2.webm";
import frog1 from "./media/prizes/frogs/1.jpg";
import frog2 from "./media/prizes/frogs/2.jpg";
import frog3 from "./media/prizes/frogs/3.jpg";
import fumo1 from "./media/prizes/fumos/1.jpg";
import fumo2 from "./media/prizes/fumos/2.jpg";
import fumo3 from "./media/prizes/fumos/3.jpg";
import miku1 from "./media/prizes/miku/1.jpg";
import miku2 from "./media/prizes/miku/2.jpg";
import miku3 from "./media/prizes/miku/3.jpg";
import waifu1 from "./media/prizes/waifus/1.jpg";
import waifu2 from "./media/prizes/waifus/2.jpg";
import waifu3 from "./media/prizes/waifus/3.jpg";

/**
 * Пять сэмплов медиа для динамичных оверлеев.
 *
 * Пул `random_meme` живёт в MediaStorage и в репозиторий целиком не
 * переносится: для стори достаточно нескольких настоящих файлов, чтобы
 * проверить изображение, видео и звук. Набор лежит в репозитории и работает без
 * бэкенда.
 */
export const storyMedia = {
  video1,
  video2,
  image1,
  image2,
  audio1,
} as const;

/** Картинки каталогов призов: настоящие кадры из MediaStorage. */
export const prizeImages = {
  frogs: [frog1, frog2, frog3],
  fumos: [fumo1, fumo2, fumo3],
  miku: [miku1, miku2, miku3],
  waifus: [waifu1, waifu2, waifu3],
} as const;
