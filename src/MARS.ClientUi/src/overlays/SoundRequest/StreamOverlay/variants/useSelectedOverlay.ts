import {
  useThemePreference,
  type ThemePreferenceDefinition,
} from "../../theme/themePreference";
import { SOUND_REQUEST_OVERLAY_VARIANT_STATE } from "../../theme/serverTheme";
import {
  DEFAULT_OVERLAY_VARIANT_ID,
  isStreamOverlayVariantId,
  type StreamOverlayVariantId,
} from "./registry";

/** Ключ в localStorage: выбор переживает перезапуск OBS. */
export const OVERLAY_STORAGE_KEY = "SoundRequestOverlayVariant";

/** Query-параметр для закрепления варианта в адресе источника OBS. */
export const OVERLAY_QUERY_KEY = "overlay";

const OVERLAY_PREFERENCE: ThemePreferenceDefinition<StreamOverlayVariantId> = {
  server: SOUND_REQUEST_OVERLAY_VARIANT_STATE,
  storageKey: OVERLAY_STORAGE_KEY,
  queryKey: OVERLAY_QUERY_KEY,
  defaultValue: DEFAULT_OVERLAY_VARIANT_ID,
  isValid: isStreamOverlayVariantId,
};

export interface SelectedOverlayState {
  variant: StreamOverlayVariantId;
  setVariant: (variant: StreamOverlayVariantId) => void;
}

/**
 * Текущий вариант оверлея.
 *
 * Приоритет: `?overlay=` в адресе → `SOUND_REQUEST_OVERLAY_VARIANT` из
 * `ConstantOverride` → localStorage → `classic`. Адрес важнее всего: источник
 * OBS можно закрепить ссылкой, и он не будет зависеть от того, что кто-то
 * выбрал на другом экране.
 */
export const useSelectedOverlay = (): SelectedOverlayState => {
  const { value, setValue } = useThemePreference(OVERLAY_PREFERENCE);

  return { variant: value, setVariant: setValue };
};
