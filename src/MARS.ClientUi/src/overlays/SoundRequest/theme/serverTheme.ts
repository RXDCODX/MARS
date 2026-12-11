import axios from "axios";

import { defaultApiConfig } from "@/shared/api/api-config";
import { RootState } from "@/shared/api/http-clients/RootState";

/**
 * Ключ темы в `RootState`.
 *
 * `typeDescription` — не контракт, а подсказка человеку, который откроет
 * `/rootstate`: какого вида значение лежит в записи.
 */
export interface ServerThemeKey {
  name: string;
  description: string;
  typeDescription: string;
}

/** Тема пульта SoundRequest. */
export const SOUND_REQUEST_LAYOUT_STATE: ServerThemeKey = {
  name: "SoundRequestLayout",
  description: "Тема пульта SoundRequest",
  typeDescription: "string: SoundRequestLayoutId",
};

/** Тема оверлея SoundRequest. */
export const SOUND_REQUEST_OVERLAY_VARIANT_STATE: ServerThemeKey = {
  name: "SoundRequestOverlayVariant",
  description: "Тема оверлея SoundRequest для OBS",
  typeDescription: "string: StreamOverlayVariantId",
};

/**
 * Ответ Admin API «такой переменной ещё нет».
 *
 * Клиент бросает исключение на `success: false`, поэтому «ключа нет» приходит
 * сюда как обычная ошибка. На чистой установке ключи создаёт бэкенд, но до
 * первого деплоя и на старых стендах это штатное состояние: молча берём
 * localStorage/дефолт, а не пишем красную ошибку в консоль при каждом открытии
 * `/sr` и `/sr/player`.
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
 * Читает значение темы из `RootState`.
 *
 * `null` означает «значения нет»: записи ещё не создали, сервер ответил
 * отказом или сеть недоступна. Возвращать исключение наружу нельзя — тема
 * должна оставаться рабочей и без бэкенда. Отсутствие ключа — штатный случай;
 * остальные ошибки логируются.
 */
export const readServerTheme = async (
  key: ServerThemeKey
): Promise<string | null> => {
  try {
    const client = new RootState(defaultApiConfig);
    const response = await client.rootStateDetail(key.name);
    // При `success: false` сгенерированный клиент уже бросил исключение, так что
    // здесь лежит только успешный ответ.
    const value = response.data.data?.value?.trim();

    return value && value.length > 0 ? value : null;
  } catch (error) {
    if (!isMissingThemeError(error)) {
      console.error(
        `[SoundRequest] не удалось прочитать тему ${key.name} из RootState`,
        error
      );
    }

    return null;
  }
};

/**
 * Сохраняет значение темы в `RootState`.
 *
 * Запись — фоновая: интерфейс уже переключился на localStorage, а отказ
 * сервера не должен откатывать выбор пользователя. Ошибка логируется, чтобы
 * расхождение между браузером и бэкендом не пропало молча.
 */
export const writeServerTheme = async (
  key: ServerThemeKey,
  value: string
): Promise<void> => {
  try {
    const client = new RootState(defaultApiConfig);
    const response = await client.rootStateCreate({
      name: key.name,
      value,
      description: key.description,
      typeDescription: key.typeDescription,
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
      `[SoundRequest] не удалось сохранить тему ${key.name} в RootState`,
      error
    );
  }
};
