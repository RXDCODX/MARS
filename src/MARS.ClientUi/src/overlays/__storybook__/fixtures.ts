import type { ChatMessage } from "@/shared/api";
import { createTestMessage } from "@/shared/utils/testMessageUtils";

/**
 * Общие фикстуры сторибука: имена, цвета и сообщения чата.
 *
 * Лежат отдельно, потому что одни и те же люди нужны и MSW-мокам (титры,
 * призы), и галерее. Копия в двух файлах разъехалась бы при первой правке.
 */
export const STORY_NAMES = [
  "RXDCODX",
  "MikuFan",
  "WaifuLover",
  "FrogKing",
  "FumoEnjoyer",
  "Pyro",
  "ChatUser",
  "TestUser",
  "NightOwl",
  "PixelCat",
  "Kitsune",
  "Sakura",
  "Dragon",
  "Luna",
  "Neko",
  "Tenshi",
  "Akuma",
  "Hikari",
  "Yuki",
  "Ren",
];

export const STORY_COLORS = [
  "#FF6B6B",
  "#4ECDC4",
  "#FFD93D",
  "#6C5CE7",
  "#00B894",
  "#0984E3",
  "#E17055",
  "#FD79A8",
];

const CHAT_TEXTS = [
  "Привет всем! 👋",
  "Как дела на стриме?",
  "Отличный момент!",
  "Спасибо за контент 🎮",
  "Вау, круто!",
  "Проверка связи.",
  "Модератор на месте.",
  "VIP тут!",
  "Что нового?",
  "Последнее сообщение!",
];

/**
 * Двадцать сообщений с разными ролями и цветами ников для превью чатов.
 *
 * Роли распределены детерминированно: стример, регулярные модераторы и VIP,
 * остальные — зрители.
 */
export function createGalleryChatMessages(): ChatMessage[] {
  return Array.from({ length: 20 }, (_, index) =>
    createTestMessage(
      `gallery-chat-${index}`,
      CHAT_TEXTS[index % CHAT_TEXTS.length],
      STORY_NAMES[index % STORY_NAMES.length],
      STORY_COLORS[index % STORY_COLORS.length],
      index % 4 === 0,
      index % 3 === 0,
      index === 0
    )
  );
}
