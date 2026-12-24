import type {
  MediaCookieOperationResultDto,
  MediaCookieProvider,
  MediaCookieVerificationStatus,
} from "@/shared/api/manual/youtubeCookies";

export type ProviderAction = "upload" | "delete" | "verify";

export type FeedbackKind = "success" | "warning" | "error" | "info";

export interface OperationFeedback {
  kind: FeedbackKind;
  title: string;
  message: string;
}

export interface ProviderDefinition {
  provider: MediaCookieProvider;
  title: string;
}

export const PROVIDER_DEFINITIONS: readonly ProviderDefinition[] = [
  { provider: "youtube", title: "YouTube" },
  { provider: "yandex-music", title: "Яндекс.Музыка" },
];

export const SOURCE_LABELS: Record<string, string> = {
  managed: "Управляемые cookies MARS",
  environment: "Резервный файл окружения",
  none: "Не настроены",
  unavailable: "Недоступны",
};

export const SOURCE_COLORS: Record<string, string | undefined> = {
  managed: "blue",
  environment: "gold",
  none: undefined,
  unavailable: "red",
};

export const VERIFICATION_LABELS: Record<
  MediaCookieVerificationStatus | string,
  string
> = {
  never: "Не выполнялась",
  verified: "Пройдена",
  rejected: "Отклонена",
  unavailable: "Не выполнена",
};

export const HEALTH_VERDICT_LABELS: Record<string, string> = {
  ok: "Работает",
  attention: "Требует внимания",
  rejected: "Cookies отклонены",
  verification_unavailable: "Проверка недоступна",
  unavailable: "Cookies недоступны",
  not_configured: "Не настроено",
  environment_fallback: "Резервный файл",
  "capabilities-missing": "Не хватает прав",
};

export const HEALTH_VERDICT_COLORS: Record<string, string | undefined> = {
  ok: "green",
  attention: "gold",
  rejected: "red",
  verification_unavailable: "gold",
  unavailable: "red",
  not_configured: undefined,
  environment_fallback: "blue",
  "capabilities-missing": "gold",
};

export const sourceLabel = (source: string): string =>
  SOURCE_LABELS[source] ?? source;

export const verificationLabel = (value: string): string =>
  VERIFICATION_LABELS[value] ?? value;

export const healthVerdictLabel = (value?: string | null): string => {
  if (!value || value.trim().length === 0) {
    return "Состояние неизвестно";
  }

  return HEALTH_VERDICT_LABELS[value] ?? value;
};

export const healthVerdictColor = (
  value?: string | null
): string | undefined =>
  value && value.trim().length > 0 ? HEALTH_VERDICT_COLORS[value] : undefined;

/** При недоступной БД зелёный `ok` вводил бы в заблуждение. */
export const effectiveHealthVerdict = (
  value: string | undefined,
  isDatabaseAvailable: boolean
): string | undefined => {
  if (!value) {
    return undefined;
  }

  return !isDatabaseAvailable && value === "ok" ? "unavailable" : value;
};

const FILE_SIZE_FORMATTER = new Intl.NumberFormat("ru-RU", {
  maximumFractionDigits: 1,
});

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} Б`;
  }

  return `${FILE_SIZE_FORMATTER.format(bytes / 1024)} КБ`;
}

const DATE_TIME_FORMATTER = new Intl.DateTimeFormat("ru-RU", {
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
});

export function formatDateTime(value?: string | null): string {
  if (!value) {
    return "—";
  }

  const date = new Date(value);

  return Number.isNaN(date.getTime()) ? "—" : DATE_TIME_FORMATTER.format(date);
}

const appendNote = (message: string, note: string): string =>
  message.trim().length > 0 ? `${message.trim()} ${note}` : note;

/**
 * Превращает результат операции сервиса в понятный пользователю блок.
 *
 * Важно не смешивать `rejected` (cookies точно недействительны) и
 * `verification-unavailable` (живая проверка не смогла выполниться, cookies не
 * сохранены). Тексты подписей намеренно разные.
 */
export function describeOperation(
  result: MediaCookieOperationResultDto,
  action: ProviderAction
): OperationFeedback {
  const message = result.message ?? "";

  switch (result.outcome) {
    case "saved": {
      return {
        kind: "success",
        title: "Cookies сохранены",
        message: message || "Cookies проверены и сохранены.",
      };
    }
    case "invalid": {
      return {
        kind: "error",
        title: "Файл не принят",
        message: message || "Файл не является корректным Netscape cookies.txt.",
      };
    }
    case "rejected": {
      if (action === "verify") {
        return {
          kind: "warning",
          title: "Проверка отклонила cookies",
          message: appendNote(
            message,
            "Активные cookies не отключены и не удалены автоматически."
          ),
        };
      }

      return {
        kind: "error",
        title: "Cookies отклонены живой проверкой",
        message: appendNote(message, "Cookies не сохранены."),
      };
    }
    case "verification-unavailable": {
      if (action === "verify") {
        return {
          kind: "warning",
          title: "Проверка недоступна",
          message: appendNote(message, "Активные cookies не изменены."),
        };
      }

      return {
        kind: "warning",
        title: "Проверка недоступна — cookies не сохранены",
        message: appendNote(
          message,
          "Это не означает, что cookies недействительны. Повторите загрузку позже."
        ),
      };
    }
    case "storage-unavailable": {
      return {
        kind: "error",
        title: "Хранилище недоступно",
        message: message || "Не удалось обратиться к хранилищу cookies.",
      };
    }
    case "deleted": {
      return {
        kind: "success",
        title: "Cookies удалены",
        message: message || "Управляемые cookies удалены.",
      };
    }
    case "verified": {
      return {
        kind: "success",
        title: "Cookies проверены",
        message: message || "Cookies успешно прошли живую проверку.",
      };
    }
    case "conflict": {
      return {
        kind: "warning",
        title: "Состояние изменилось",
        message: appendNote(message, "Обновите состояние и повторите."),
      };
    }
    case "not-configured": {
      return {
        kind: "warning",
        title: "Cookies не настроены",
        message: message || "Активные cookies для провайдера не настроены.",
      };
    }
    case "unavailable": {
      return {
        kind: "warning",
        title: "Cookies недоступны",
        message: message || "Сохранённые cookies сейчас недоступны.",
      };
    }
    default: {
      return {
        kind: result.succeeded ? "success" : "error",
        title: result.succeeded
          ? "Операция выполнена"
          : "Операция не выполнена",
        message: message || "Сервис не вернул описание результата.",
      };
    }
  }
}
