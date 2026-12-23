import { useCallback, useSyncExternalStore } from "react";

import { soundRequestConnection } from "@/shared/api/realtime/hubConnections";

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
  /** Запись в `ConstantOverride`, общая для всех браузеров. */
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

interface ThemeStore {
  definition: ThemePreferenceDefinition<string>;
  value: string;
  listeners: Set<() => void>;
  releaseConnection: (() => void) | null;
  hasLocalSelection: boolean;
  initializedServer: boolean;
}

const stores = new Map<string, ThemeStore>();

const notify = (store: ThemeStore): void => {
  for (const listener of [...store.listeners]) {
    listener();
  }
};

const updateValue = (
  store: ThemeStore,
  value: string,
  options: { syncQuery?: boolean; persist?: boolean } = {}
): void => {
  if (!store.definition.isValid(value)) {
    return;
  }

  if (store.value === value) {
    return;
  }

  store.value = value;

  if (options.persist !== false) {
    writeStoredTheme(store.definition, value);
  }

  if (options.syncQuery) {
    syncQueryTheme(store.definition, value);
  }

  notify(store);
};

const readServerThemeForStore = (store: ThemeStore): void => {
  if (store.initializedServer) {
    return;
  }

  store.initializedServer = true;

  if (readQueryTheme(store.definition)) {
    return;
  }

  void readServerTheme(store.definition.server).then(serverValue => {
    if (store.hasLocalSelection || !store.definition.isValid(serverValue)) {
      return;
    }

    updateValue(store, serverValue, { persist: true, syncQuery: false });
  });
};

const subscribeToRootState = (store: ThemeStore): (() => void) => {
  if (store.releaseConnection !== null) {
    return store.releaseConnection;
  }

  const handler = (payload: unknown): void => {
    if (!payload || typeof payload !== "object") {
      return;
    }

    const change = payload as { name?: unknown; value?: unknown };
    if (change.name !== store.definition.server.name) {
      return;
    }

    if (change.value === undefined || change.value === null) {
      return;
    }

    const value = String(change.value).trim();
    if (value.length === 0) {
      const fallback =
        readStoredTheme(store.definition) ?? store.definition.defaultValue;
      updateValue(store, fallback, { persist: true, syncQuery: true });
      return;
    }

    if (store.definition.isValid(value)) {
      updateValue(store, value, { persist: true, syncQuery: true });
    }
  };

  const release = soundRequestConnection.acquire({
    RootStateChanged: handler as (payload: never) => void,
  });
  void soundRequestConnection.start().catch(() => {
    // Тема остаётся рабочей и без сокета: live-события — улучшение, а не условие старта.
  });
  store.releaseConnection = release;

  return release;
};

const subscribeToStore = (
  store: ThemeStore,
  listener: () => void
): (() => void) => {
  store.listeners.add(listener);
  let released = false;

  const release = (): void => {
    if (released) {
      return;
    }
    released = true;
    store.listeners.delete(listener);

    if (store.listeners.size === 0) {
      store.releaseConnection?.();
      store.releaseConnection = null;
      stores.delete(store.definition.storageKey);
    }
  };

  readServerThemeForStore(store);
  if (typeof window !== "undefined") {
    subscribeToRootState(store);

    const handleStorage = (event: StorageEvent): void => {
      if (
        event.key !== store.definition.storageKey ||
        event.newValue === null ||
        !store.definition.isValid(event.newValue)
      ) {
        return;
      }

      updateValue(store, event.newValue, {
        persist: false,
        syncQuery: true,
      });
    };
    const handlePopState = (): void => {
      const next = readInitialTheme(store.definition);
      updateValue(store, next, { persist: false, syncQuery: false });
    };

    window.addEventListener("storage", handleStorage);
    window.addEventListener("popstate", handlePopState);

    return () => {
      window.removeEventListener("storage", handleStorage);
      window.removeEventListener("popstate", handlePopState);
      release();
    };
  }

  return release;
};

const getStore = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>
): ThemeStore => {
  const existing = stores.get(definition.storageKey);
  if (existing) {
    existing.definition = definition as ThemePreferenceDefinition<string>;
    return existing;
  }

  const store: ThemeStore = {
    definition: definition as ThemePreferenceDefinition<string>,
    value: readInitialTheme(definition),
    listeners: new Set(),
    releaseConnection: null,
    hasLocalSelection: false,
    initializedServer: false,
  };
  stores.set(definition.storageKey, store);
  return store;
};

/**
 * Тема пульта или оверлея с живым обновлением.
 *
 * Начальное значение без сети: `?layout=`/`?overlay=` или localStorage. Значение
 * из ConstantOverride подхватывается асинхронно, а live-события
 * RootStateChanged из SoundRequestHub и storage-события соседних вкладок
 * обновляют тему и адрес без перезагрузки страницы.
 */
export const useThemePreference = <TValue extends string>(
  definition: ThemePreferenceDefinition<TValue>
): ThemePreference<TValue> => {
  const store = getStore(definition);

  const subscribe = useCallback(
    (listener: () => void) => subscribeToStore(store, listener),
    [store]
  );
  const value = useSyncExternalStore(
    subscribe,
    () => store.value,
    () => readInitialTheme(definition)
  ) as TValue;

  const setValue = useCallback(
    (next: TValue) => {
      const current = getStore(definition);
      current.hasLocalSelection = true;
      updateValue(current, next, { persist: true, syncQuery: true });
      void writeServerTheme(definition.server, next);
    },
    [definition]
  );

  return { value, setValue };
};
