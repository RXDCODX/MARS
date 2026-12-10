import { useCallback, useEffect, useState } from "react";

import {
  DEFAULT_LAYOUT_ID,
  isSoundRequestLayoutId,
  type SoundRequestLayoutId,
} from "./layouts";

/** Ключ в localStorage: выбор переживает перезапуск OBS. */
export const LAYOUT_STORAGE_KEY = "SoundRequestLayoutId";

/** Query-параметр: позволяет закрепить раскладку в адресе источника OBS. */
export const LAYOUT_QUERY_KEY = "layout";

const readQueryLayout = (): SoundRequestLayoutId | undefined => {
  if (typeof window === "undefined") {
    return undefined;
  }

  const value = new URLSearchParams(window.location.search).get(
    LAYOUT_QUERY_KEY
  );

  return isSoundRequestLayoutId(value) ? value : undefined;
};

const readStoredLayout = (): SoundRequestLayoutId | undefined => {
  if (typeof window === "undefined") {
    return undefined;
  }

  try {
    const value = window.localStorage.getItem(LAYOUT_STORAGE_KEY);

    return isSoundRequestLayoutId(value) ? value : undefined;
  } catch {
    // Приватный режим или запрет хранилища: остаёмся на дефолте.
    return undefined;
  }
};

export const readInitialLayout = (): SoundRequestLayoutId =>
  readQueryLayout() ?? readStoredLayout() ?? DEFAULT_LAYOUT_ID;

const writeStoredLayout = (layout: SoundRequestLayoutId): void => {
  try {
    window.localStorage.setItem(LAYOUT_STORAGE_KEY, layout);
  } catch {
    // Сохранение — удобство, а не условие работы пульта.
  }
};

const syncQueryLayout = (layout: SoundRequestLayoutId): void => {
  if (typeof window === "undefined") {
    return;
  }

  const url = new URL(window.location.href);

  if (layout === DEFAULT_LAYOUT_ID) {
    url.searchParams.delete(LAYOUT_QUERY_KEY);
  } else {
    url.searchParams.set(LAYOUT_QUERY_KEY, layout);
  }

  window.history.replaceState(null, "", url);
};

export interface SelectedLayoutState {
  layout: SoundRequestLayoutId;
  setLayout: (layout: SoundRequestLayoutId) => void;
}

/**
 * Текущая раскладка пульта.
 *
 * Приоритет: `?layout=` в адресе → localStorage → «классический». Адрес важнее
 * хранилища, чтобы источник OBS можно было закрепить ссылкой и не зависеть от
 * того, что кто-то выбрал в браузере.
 */
export const useSelectedLayout = (): SelectedLayoutState => {
  const [layout, setLayoutState] =
    useState<SoundRequestLayoutId>(readInitialLayout);

  const setLayout = useCallback((next: SoundRequestLayoutId) => {
    setLayoutState(next);
    writeStoredLayout(next);
    syncQueryLayout(next);
  }, []);

  // Переход по ссылке с другим `?layout=` внутри той же страницы.
  useEffect(() => {
    const handlePopState = () => setLayoutState(readInitialLayout());
    window.addEventListener("popstate", handlePopState);

    return () => window.removeEventListener("popstate", handlePopState);
  }, []);

  return { layout, setLayout };
};
