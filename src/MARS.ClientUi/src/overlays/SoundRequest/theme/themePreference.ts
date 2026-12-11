import { useCallback, useEffect, useRef, useState } from "react";

import {
  readServerTheme,
  type ServerThemeKey,
  writeServerTheme,
} from "./serverTheme";

/**
 * Описание темы, которую можно выбрать в интерфейсе.
 *
 * Хуку всё равно, что это — раскладка пульта или вариант оверлея: он знает
 * только, где искать значение (адрес, бэкенд, localStorage) и как проверить,
 * что оно своё.
 */
export interface ThemePreferenceDefinition<TValue extends string> {
  /** Запись в `RootState`, общая для всех браузеров. */
  server: ServerThemeKey;
  /** Ключ localStorage — кэш и офлайн-фолбэк. */
  storageKey: string;
  /** Query-параметр для закрепления выбора в адресе источника OBS. */
  queryKey: string;
  defaultValue: TValue;
  isValid: (value: unknown) => value is TValue;
}

export interface ThemePreference<TValue extends string> {
  value: TValue;
  setValue: (next: TValue) => void;
}

const readQueryTheme = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>
): TValue | undefined => {
  if (typeof window === "undefined") {
    return undefined;
  }

  const value = new URLSearchParams(window.location.search).get(
    definition.queryKey
  );

  return definition.isValid(value) ? value : undefined;
};

const readStoredTheme = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>
): TValue | undefined => {
  if (typeof window === "undefined") {
    return undefined;
  }

  try {
    const value = window.localStorage.getItem(definition.storageKey);

    return definition.isValid(value) ? value : undefined;
  } catch {
    // Приватный режим или запрет хранилища: остаёмся на дефолте.
    return undefined;
  }
};

/**
 * Начальное значение без обращения к сети.
 *
 * Приоритет: `?layout=`/`?overlay=` → localStorage → дефолт. Значение из
 * бэкенда приезжает асинхронно и встаёт между адресом и localStorage — см.
 * `useThemePreference`.
 */
export const readInitialTheme = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>
): TValue =>
  readQueryTheme(definition) ??
  readStoredTheme(definition) ??
  definition.defaultValue;

const writeStoredTheme = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>,
  value: TValue
): void => {
  if (typeof window === "undefined") {
    return;
  }

  try {
    window.localStorage.setItem(definition.storageKey, value);
  } catch {
    // Сохранение — удобство, а не условие работы виджета.
  }
};

const syncQueryTheme = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>,
  value: TValue
): void => {
  if (typeof window === "undefined") {
    return;
  }

  const url = new URL(window.location.href);

  if (value === definition.defaultValue) {
    url.searchParams.delete(definition.queryKey);
  } else {
    url.searchParams.set(definition.queryKey, value);
  }

  window.history.replaceState(null, "", url);
};

/**
 * Текущая тема с общей для пульта и оверлея логикой.
 *
 * Приоритет: адрес → бэкенд → localStorage → дефолт. Адрес главнее всего,
 * чтобы источник OBS можно было закрепить ссылкой. Бэкенд главнее localStorage,
 * чтобы выбор, сделанный на другом устройстве, подхватывался здесь. Пока ответ
 * сервера не пришёл, интерфейс работает на кэше и не ждёт сеть.
 */
export const useThemePreference = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>
): ThemePreference<TValue> => {
  const [value, setValueState] = useState<TValue>(() =>
    readInitialTheme(definition)
  );
  // Выбор пользователя важнее медленного ответа сервера: если он успел нажать
  // кнопку, пришедшее следом старое значение не должно откатить интерфейс.
  const hasUserSelected = useRef(false);

  useEffect(() => {
    if (readQueryTheme(definition)) {
      return;
    }

    let isCancelled = false;

    void readServerTheme(definition.server).then(serverValue => {
      if (isCancelled || hasUserSelected.current) {
        return;
      }

      if (!definition.isValid(serverValue)) {
        return;
      }

      setValueState(serverValue);
      writeStoredTheme(definition, serverValue);
    });

    return () => {
      isCancelled = true;
    };
  }, [definition]);

  // Переход по ссылке с другим `?layout=`/`?overlay=` внутри той же страницы.
  useEffect(() => {
    if (typeof window === "undefined") {
      return;
    }

    const handlePopState = () => setValueState(readInitialTheme(definition));

    window.addEventListener("popstate", handlePopState);

    return () => window.removeEventListener("popstate", handlePopState);
  }, [definition]);

  const setValue = useCallback(
    (next: TValue) => {
      hasUserSelected.current = true;
      setValueState(next);
      writeStoredTheme(definition, next);
      syncQueryTheme(definition, next);
      void writeServerTheme(definition.server, next);
    },
    [definition]
  );

  return { value, setValue };
};
