import axios from "axios";

import { defaultApiConfig } from "@/shared/api/api-config";
import { ConstantOverride } from "@/shared/api/http-clients/ConstantOverride";

/**
 * Ключ темы в `.constants` и в рантайм-переопределениях `ConstantOverride`.
 *
 * `name` совпадает с ключом `.constants`: его понимают и каталог констант, и
 * переопределения, и live-события об их изменении.
 */
export interface ServerThemeKey {
  name: string;
  description: string;
}

/** Тема пульта SoundRequest. */
export const SOUND_REQUEST_LAYOUT_STATE: ServerThemeKey = {
  name: "SOUND_REQUEST_LAYOUT",
  description: "Тема пульта SoundRequest",
};

/** Тема оверлея SoundRequest. */
export const SOUND_REQUEST_OVERLAY_VARIANT_STATE: ServerThemeKey = {
  name: "SOUND_REQUEST_OVERLAY_VARIANT",
  description: "Тема оверлея SoundRequest для OBS",
};

/**
 * Ответ Admin API «такой переменной ещё нет».
 *
 * Клиент бросает исключение на `success: false`, поэтому «ключа нет» приходит
 * сюда как обычная ошибка. На чистой установке переопределений нет, и это
 * штатное состояние: молча берём localStorage/дефолт, а не пишем красную
 * ошибку в консоль при каждом открытии `/sr` и `/sr/player`.
 */
const isMissingThemeError = (error: unknown): boolean => {
  if (axios.isAxiosError(error) && error.response?.status === 404) {
    return true;
  }

  return (
    error instanceof Error &&
    /не найдена|не найден|not found/i.test(error.message)
  );
};

/**
 * Читает значение темы из `ConstantOverride`.
 *
 * `null` означает «значения нет»: переопределение ещё не создали, сервер
 * ответил отказом или сеть недоступна. Возвращать исключение наружу нельзя —
 * тема должна оставаться рабочей и без бэкенда. Отсутствие ключа — штатный
 * случай; остальные ошибки логируются.
 */
export const readServerTheme = async (
  key: ServerThemeKey
): Promise<string | null> => {
  try {
    const client = new ConstantOverride(defaultApiConfig);
    const response = await client.constantOverrideDetail(key.name);
    // При `success: false` сгенерированный клиент уже бросил исключение, так что
    // здесь лежит только успешный ответ.
    const value = response.data.data?.value?.trim();

    return value && value.length > 0 ? value : null;
  } catch (error) {
    if (!isMissingThemeError(error)) {
      console.error(
        `[SoundRequest] не удалось прочитать тему ${key.name} из ConstantOverride`,
        error
      );
    }

    return null;
  }
};

/**
 * Сохраняет значение темы в `ConstantOverride`.
 *
 * POST — upsert: создаёт переопределение или обновляет существующее. Запись
 * фоновая: интерфейс уже переключился на localStorage, а отказ сервера не
 * должен откатывать выбор пользователя. Ошибка логируется, чтобы расхождение
 * между браузером и бэкендом не пропало молча.
 */
export const writeServerTheme = async (
  key: ServerThemeKey,
  value: string
): Promise<void> => {
  try {
    const client = new ConstantOverride(defaultApiConfig);
    const response = await client.constantOverrideCreate({
      key: key.name,
      value,
      description: key.description,
    });

    if (!response.data?.success) {
      console.error(
        `[SoundRequest] сервер не сохранил тему ${key.name}: ${
          response.data?.message ?? "причина не указана"
        }`
      );
    }
  } catch (error) {
    console.error(
      `[SoundRequest] не удалось сохранить тему ${key.name} в ConstantOverride`,
      error
    );
  }
};
