/**
 * Чистые помощники страницы Steam: разбор ввода, подписи статусов.
 *
 * Держатся отдельно от компонентов, чтобы проверяться тестами без разметки.
 */

import type {
  SteamAccountDto,
  SteamLoginStatusDto,
  SteamStreamerDto,
  SteamTargetDto,
} from "@/shared/api/steam";

export interface AccountState {
  kind: "disconnected" | "login-required" | "degraded" | "connected";
  label: string;
  color: string;
}

/** Состояние аккаунта для бейджа в карточке входа. */
export function describeAccount(account: SteamAccountDto | null): AccountState {
  if (account === null) {
    return { kind: "disconnected", label: "Не подключён", color: "default" };
  }

  if (account.lastError) {
    return { kind: "degraded", label: "Сбой входа", color: "error" };
  }

  if (!account.hasRefreshToken) {
    return { kind: "login-required", label: "Нужен вход", color: "warning" };
  }

  return { kind: "connected", label: "Подключён", color: "success" };
}

export interface TargetStatus {
  text: string;
  color: string;
}

/**
 * Подпись живого состояния цели.
 *
 * Сервис отдаёт только «в лобби» и «не в лобби»; остальные значения
 * показываются как есть, чтобы новая формулировка сервера не превратилась в
 * пустую ячейку.
 */
export function describeTargetStatus(status: string | undefined): TargetStatus {
  if (!status) {
    return { text: "Нет данных", color: "default" };
  }

  const normalized = status.trim().toLowerCase();

  if (normalized === "в лобби") {
    return { text: "В лобби", color: "success" };
  }

  if (normalized === "не в лобби") {
    return { text: "Не в лобби", color: "default" };
  }

  return { text: status, color: "default" };
}

/**
 * Список appid из строки через запятую, пробел или точку с запятой.
 *
 * Повторы схлопываются: сервис фильтрует presence по `Contains`, и второй такой
 * же appid ничего не меняет. Мусор в строке — ошибка, а не молчаливый пропуск:
 * иначе цель сохранится без нужной игры и будет тихо пропускать лобби.
 */
export function parseAppIds(value: string): number[] {
  const tokens = value.split(/[\s,;]+/).filter(Boolean);
  const appIds: number[] = [];

  for (const token of tokens) {
    if (!/^\d+$/.test(token)) {
      throw new Error(`«${token}» не похоже на appid`);
    }

    const appId = Number(token);

    if (!Number.isSafeInteger(appId) || appId <= 0) {
      throw new Error(`«${token}» не похоже на appid`);
    }

    if (!appIds.includes(appId)) {
      appIds.push(appId);
    }
  }

  return appIds;
}

export function formatAppIds(appIds: number[]): string {
  return appIds.join(", ");
}

export interface GuardRequirement {
  codeType: string;
  emailDomain: string | null;
}

/**
 * Требование кода Steam Guard.
 *
 * Контракт упаковывает тип кода и домен почты в `message` как
 * `codeType|emailDomain` — отдельных полей в DTO нет.
 */
export function parseGuardMessage(
  status: SteamLoginStatusDto | null
): GuardRequirement | null {
  if (status?.status !== "guard-required") {
    return null;
  }

  const [codeType, emailDomain] = (status.message ?? "").split("|");

  return {
    codeType: codeType || "device",
    emailDomain: emailDomain || null,
  };
}

/** Подсказка, откуда взять код Guard. */
export function guardHint(requirement: GuardRequirement): string {
  if (requirement.codeType.toLowerCase() === "email") {
    return requirement.emailDomain
      ? `Введите код из письма на ${requirement.emailDomain}.`
      : "Введите код из письма Steam.";
  }

  return "Введите код из приложения Steam Guard.";
}

export function isSteamId64(value: string): boolean {
  return /^\d{17}$/.test(value.trim());
}

/**
 * Discord user ID — снежинка из 17–20 цифр.
 *
 * Поле цели необязательное: пустая строка означает «маршрут через Discord
 * выключен», и это проверяется до вызова помощника, а не внутри него.
 */
export function isDiscordUserId(value: string): boolean {
  return /^\d{17,20}$/.test(value.trim());
}

export interface TargetRow {
  target: SteamTargetDto;
  streamer: SteamStreamerDto;
}

/** Цели всех стримеров в одном списке для таблицы. */
export function collectTargets(streamers: SteamStreamerDto[]): TargetRow[] {
  return streamers.flatMap(streamer =>
    streamer.targets.map(target => ({ target, streamer }))
  );
}
