/** Предел размера тела userscript на сервере (байты UTF-8). */
export const MAX_USERSCRIPT_BYTES = 131_072;

/**
 * Имена параметров, с которыми userscript вызывает активное тело скрипта.
 * Список совпадает с контрактом userscript-рантайма.
 */
export const USERSCRIPT_CONTEXT_PARAMETERS = [
  "GM_cookie",
  "GM_xmlhttpRequest",
  "GM_getValue",
  "GM_setValue",
  "GM_notification",
  "GM_registerMenuCommand",
  "baseUrl",
  "loaderVersion",
  "scriptRevision",
  "provider",
  "hostname",
  "providerRoots",
  "reportClientLog",
] as const;

export interface UserscriptDraftValidation {
  valid: boolean;
  error?: string;
  bytes: number;
  characters: number;
}

const TEXT_ENCODER = new TextEncoder();

/**
 * Проверяет черновик userscript до отправки на сервер.
 *
 * Синтаксис проверяется через `new Function`: тело компилируется с теми же
 * именами параметров, но не выполняется.
 */
export function validateUserscriptDraft(
  draft: string
): UserscriptDraftValidation {
  const characters = draft.length;
  const bytes = TEXT_ENCODER.encode(draft).length;

  if (draft.trim().length === 0) {
    return {
      valid: false,
      error: "Код userscript не может быть пустым.",
      bytes,
      characters,
    };
  }

  if (bytes > MAX_USERSCRIPT_BYTES) {
    return {
      valid: false,
      error: `Размер кода ${bytes} байт превышает предел ${MAX_USERSCRIPT_BYTES} байт.`,
      bytes,
      characters,
    };
  }

  try {
    // Только компиляция тела, без вызова: проверяем синтаксис до сохранения.
    new Function(...USERSCRIPT_CONTEXT_PARAMETERS, draft);
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);

    return {
      valid: false,
      error: `Синтаксическая ошибка: ${message}`,
      bytes,
      characters,
    };
  }

  return { valid: true, bytes, characters };
}

export interface MediaCookieCodeEditorProperties {
  value: string;
  onChange?: (value: string) => void;
  readOnly?: boolean;
  ariaLabel: string;
  ariaDescribedBy?: string;
  minHeight?: number;
}

export async function copyTextToClipboard(value: string): Promise<boolean> {
  if (typeof navigator !== "undefined" && navigator.clipboard?.writeText) {
    try {
      await navigator.clipboard.writeText(value);
      return true;
    } catch {
      // Переходим к запасному способу ниже.
    }
  }

  try {
    const textarea = document.createElement("textarea");
    textarea.value = value;
    textarea.setAttribute("readonly", "");
    textarea.style.position = "fixed";
    textarea.style.opacity = "0";
    document.body.append(textarea);
    textarea.select();
    const copied = document.execCommand("copy");
    textarea.remove();
    return copied;
  } catch {
    return false;
  }
}

export function downloadTextFile(
  fileName: string,
  content: string,
  mimeType = "text/javascript"
): void {
  const blob = new Blob([content], { type: `${mimeType};charset=utf-8` });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");

  link.href = url;
  link.download = fileName;
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}

export const LOG_PROVIDER_OPTIONS = [
  { value: "", label: "Все провайдеры" },
  { value: "youtube", label: "YouTube" },
  { value: "yandex-music", label: "Яндекс.Музыка" },
] as const;

export const LOG_SOURCE_OPTIONS = [
  { value: "", label: "Все источники" },
  { value: "userscript", label: "Userscript" },
  { value: "manual", label: "Ручная загрузка" },
  { value: "scheduled", label: "По расписанию" },
  { value: "telegram", label: "Telegram" },
  { value: "script", label: "Скрипт" },
  { value: "client", label: "Клиент" },
] as const;

const PROVIDER_LABELS: Record<string, string> = {
  youtube: "YouTube",
  "yandex-music": "Яндекс.Музыка",
};

const LOG_SOURCE_LABELS: Record<string, string> = {
  userscript: "Userscript",
  manual: "Ручная загрузка",
  scheduled: "По расписанию",
  telegram: "Telegram",
  script: "Скрипт",
  client: "Клиент",
};

const LOG_LEVEL_LABELS: Record<string, string> = {
  info: "Информация",
  warning: "Предупреждение",
  error: "Ошибка",
};

const LOG_LEVEL_COLORS: Record<string, string | undefined> = {
  info: "blue",
  warning: "gold",
  error: "red",
};

export function providerLabel(value?: string | null): string {
  if (!value || value.trim().length === 0) {
    return "—";
  }

  return PROVIDER_LABELS[value] ?? value;
}

export function logSourceLabel(value?: string | null): string {
  if (!value || value.trim().length === 0) {
    return "—";
  }

  return LOG_SOURCE_LABELS[value] ?? value;
}

export function logLevelLabel(value: string): string {
  if (!value || value.trim().length === 0) {
    return "—";
  }

  return LOG_LEVEL_LABELS[value] ?? value;
}

export function logLevelColor(value: string): string | undefined {
  return LOG_LEVEL_COLORS[value];
}

const LOG_TIME_FORMATTER = new Intl.DateTimeFormat("ru-RU", {
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
  second: "2-digit",
});

export function formatLogTime(value?: string | null): string {
  if (!value) {
    return "—";
  }

  const date = new Date(value);

  return Number.isNaN(date.getTime()) ? "—" : LOG_TIME_FORMATTER.format(date);
}

export function formatDurationMs(value?: number | null): string {
  if (value === null || value === undefined || !Number.isFinite(value)) {
    return "—";
  }

  return `${value} мс`;
}
