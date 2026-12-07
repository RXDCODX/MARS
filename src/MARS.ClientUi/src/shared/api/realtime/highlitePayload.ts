import type { ChatMessage } from "@/shared/api";

import { normalizeChatMessage } from "./chatMessage";
import { readHighliteText } from "./highliteMessage";

/**
 * Разобранная ветка события `Highlite`.
 */
export interface HighlitePayload {
  /** Идентификатор сообщения: по нему экран удаляет конкретную плашку. */
  id: string;
  message: ChatMessage;
  /** Цвет плашки; пустая строка на проводе означает белый. */
  color: string;
}

const DEFAULT_COLOR = "#ffffff";

const asRecord = (value: unknown): Record<string, unknown> | undefined =>
  value !== null && typeof value === "object" && !Array.isArray(value)
    ? (value as Record<string, unknown>)
    : undefined;

/**
 * Разбирает ветку `Highlite` в сообщение для рендера.
 *
 * На проводе лежит `{ id, message: ChatMessageEvent, color }`. Старый формат
 * (`message` — строка текста) остаётся рабочим: при откате сервера плашка
 * покажет текст без ника, а не пропадёт целиком.
 *
 * Вынесено из компонента, чтобы форму можно было проверить тестом без
 * браузера: это единственное место, где встречаются две формы payload.
 */
export function readHighlitePayload(payload: unknown): HighlitePayload | null {
  const branch = asRecord(payload);

  if (branch === undefined) {
    return null;
  }

  const branchId = typeof branch.id === "string" ? branch.id : undefined;
  const rawMessage = branch.message;

  const normalized =
    normalizeChatMessage(rawMessage, branchId) ??
    normalizeChatMessage({ message: readHighliteText(rawMessage) }, branchId);

  if (normalized === null) {
    return null;
  }

  // `normalizeChatMessage` берёт ник из `userName`, а событие присылает
  // отдельное `displayName`. Показываем отображаемое имя, если оно есть.
  const decodedRecord = asRecord(rawMessage);

  if (
    decodedRecord !== undefined &&
    typeof decodedRecord.displayName === "string" &&
    decodedRecord.displayName.length > 0
  ) {
    normalized.displayName = decodedRecord.displayName;
  }

  const color =
    typeof branch.color === "string" && branch.color.length > 0
      ? branch.color
      : normalized.hexColor && normalized.hexColor !== "white"
        ? normalized.hexColor
        : DEFAULT_COLOR;

  return {
    id: branchId ?? normalized.id,
    message: normalized,
    color,
  };
}
