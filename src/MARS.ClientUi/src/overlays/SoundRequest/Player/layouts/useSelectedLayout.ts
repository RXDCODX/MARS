import {
  readInitialTheme,
  useThemePreference,
  type ThemePreferenceDefinition,
} from "../../theme/themePreference";
import { SOUND_REQUEST_LAYOUT_STATE } from "../../theme/serverTheme";
import {
  DEFAULT_LAYOUT_ID,
  isSoundRequestLayoutId,
  type SoundRequestLayoutId,
} from "./layouts";

/** Ключ в localStorage: выбор переживает перезапуск OBS. */
export const LAYOUT_STORAGE_KEY = "SoundRequestLayoutId";

/** Query-параметр: позволяет закрепить раскладку в адресе источника OBS. */
export const LAYOUT_QUERY_KEY = "layout";

const LAYOUT_PREFERENCE: ThemePreferenceDefinition<SoundRequestLayoutId> = {
  server: SOUND_REQUEST_LAYOUT_STATE,
  storageKey: LAYOUT_STORAGE_KEY,
  queryKey: LAYOUT_QUERY_KEY,
  defaultValue: DEFAULT_LAYOUT_ID,
  isValid: isSoundRequestLayoutId,
};

/** Начальная раскладка без сети: адрес → localStorage → «классический». */
export const readInitialLayout = (): SoundRequestLayoutId =>
  readInitialTheme(LAYOUT_PREFERENCE);

export interface SelectedLayoutState {
  layout: SoundRequestLayoutId;
  setLayout: (layout: SoundRequestLayoutId) => void;
}

/**
 * Текущая раскладка пульта.
 *
 * Приоритет: `?layout=` в адресе → `SoundRequestLayout` из `RootState` →
 * localStorage → «классический». Выбор пишется во все три места, поэтому пульт
 * и источник OBS открываются с одной темой.
 */
export const useSelectedLayout = (): SelectedLayoutState => {
  const { value, setValue } = useThemePreference(LAYOUT_PREFERENCE);

  return { layout: value, setLayout: setValue };
};
