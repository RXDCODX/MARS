import { useCallback, useState } from "react";

import {
  DEFAULT_OVERLAY_VARIANT_ID,
  isStreamOverlayVariantId,
  type StreamOverlayVariantId,
} from "./registry";

/** Ключ в localStorage: выбор переживает перезапуск OBS. */
export const OVERLAY_STORAGE_KEY = "SoundRequestOverlayVariant";

/** Query-параметр для закрепления варианта в адресе источника OBS. */
export const OVERLAY_QUERY_KEY = "overlay";

const readQuery = (): StreamOverlayVariantId | undefined => {
  if (typeof window === "undefined") return undefined;

  const value = new URLSearchParams(window.location.search).get(
    OVERLAY_QUERY_KEY
  );

  return isStreamOverlayVariantId(value) ? value : undefined;
};

const readStored = (): StreamOverlayVariantId | undefined => {
  if (typeof window === "undefined") return undefined;

  try {
    const value = window.localStorage.getItem(OVERLAY_STORAGE_KEY);

    return isStreamOverlayVariantId(value) ? value : undefined;
  } catch {
    return undefined;
  }
};

export const readInitialOverlayVariant = (): StreamOverlayVariantId =>
  readQuery() ?? readStored() ?? DEFAULT_OVERLAY_VARIANT_ID;

const writeStored = (variant: StreamOverlayVariantId): void => {
  try {
    window.localStorage.setItem(OVERLAY_STORAGE_KEY, variant);
  } catch {
    // Хранилище недоступно — выбор живёт до перезагрузки.
  }
};

const syncQuery = (variant: StreamOverlayVariantId): void => {
  if (typeof window === "undefined") return;

  const url = new URL(window.location.href);

  if (variant === DEFAULT_OVERLAY_VARIANT_ID) {
    url.searchParams.delete(OVERLAY_QUERY_KEY);
  } else {
    url.searchParams.set(OVERLAY_QUERY_KEY, variant);
  }

  window.history.replaceState(null, "", url);
};

export interface SelectedOverlayState {
  variant: StreamOverlayVariantId;
  setVariant: (variant: StreamOverlayVariantId) => void;
}

/**
 * Текущий вариант оверлея: `?overlay=` → localStorage → `classic`.
 *
 * Адрес важнее хранилища: источник OBS можно закрепить ссылкой, и он не будет
 * зависеть от того, что кто-то выбрал кнопкой на другом экране.
 */
export const useSelectedOverlay = (): SelectedOverlayState => {
  const [variant, setVariantState] = useState<StreamOverlayVariantId>(
    readInitialOverlayVariant
  );

  const setVariant = useCallback((next: StreamOverlayVariantId) => {
    setVariantState(next);
    writeStored(next);
    syncQuery(next);
  }, []);

  return { variant, setVariant };
};
