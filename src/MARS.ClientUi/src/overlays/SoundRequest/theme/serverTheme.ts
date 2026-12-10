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
 * Читает значение темы из `RootState`.
 *
 * `null` означает «значения нет»: записи ещё не создали, сервер ответил
 * отказом или сеть недоступна. Возвращать исключение наружу нельзя — тема
 * должна оставаться рабочей и без бэкенда, поэтому ошибка только логируется.
 */
export const readServerTheme = async (
  key: ServerThemeKey
): Promise<string | null> => {
  try {
    const client = new RootState(defaultApiConfig);
    const response = await client.rootStateDetail(key.name);
    const operation = response.data;

    if (!operation?.success) {
      return null;
    }

    const value = operation.data?.value?.trim();

    return value && value.length > 0 ? value : null;
  } catch (error) {
    console.error(
      `[SoundRequest] не удалось прочитать тему ${key.name} из RootState`,
      error
    );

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
