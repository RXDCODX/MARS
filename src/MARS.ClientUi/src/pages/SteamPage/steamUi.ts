/**
 * Чистые помощники страницы Steam: разбор ввода, подписи статусов.
 *
 * Держатся отдельно от компонентов, чтобы проверяться тестами без разметки.
 */

import type {
  SteamAccountDto,
  SteamLoginStatusDto,
  SteamStreamerDto,
  SteamTargetCheckDto,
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
  tooltip?: string;
}

/** Цель не в друзьях у бот-аккаунта — ей можно отправить приглашение. */
export function isTargetNotFriends(status: string | undefined): boolean {
  return status?.trim().toLowerCase() === "не в друзьях";
}

/**
 * Подпись живого состояния цели.
 *
 * Сервис отдаёт четыре стабильные строки; «не в друзьях» — ошибка настройки, её
 * подсвечиваем предупреждением, «steam офлайн» — нейтральное состояние.
 * Незнакомое значение показывается как есть, чтобы новая формулировка сервера
 * не превратилась в пустую ячейку.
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

  if (isTargetNotFriends(status)) {
    return {
      text: "Не в друзьях",
      color: "warning",
      tooltip: "Цель должна добавить бота в друзья Steam",
    };
  }

  if (normalized === "steam офлайн") {
    return { text: "Steam офлайн", color: "default" };
  }

  return { text: status, color: "default" };
}

export interface TargetCheck {
  color: "success" | "error" | "default";
  text: string;
  tooltip: string;
}

const TARGET_CHECK_TOOLTIPS: Record<string, string> = {
  ok: "Цель в сети, presence приходит, игра отслеживается",
  "account-offline":
    "Войдите Steam-аккаунтом бота: без подключения presence недоступен",
  "not-friend":
    "Цель должна быть в друзьях у бот-аккаунта Steam: без дружбы Steam не отдаёт presence",
  "presence-missing":
    "Steam ещё не прислал данные о цели после входа бота — проверьте дружбу и подключение аккаунта",
  "target-offline":
    "В Steam-статусе «Невидимка» или офлайн Steam не сообщает друзьям игру и лобби — включите обычный статус",
  "untracked-game":
    "Добавьте appid этой игры в настройки цели, иначе её лобби не отслеживаются",
};

/**
 * Подпись проверки готовности цели.
 *
 * Текст приходит с сервера, а подсказка собирает понятное пояснение по коду
 * причины; незнакомый код показывает сообщение сервера как есть.
 */
export function describeTargetCheck(
  check: SteamTargetCheckDto | undefined
): TargetCheck {
  if (!check) {
    return { color: "default", text: "Нет данных", tooltip: "Нет данных" };
  }

  return {
    color: check.isOk ? "success" : "error",
    text: check.message,
    tooltip: TARGET_CHECK_TOOLTIPS[check.code] ?? check.message,
  };
}

export interface TargetRoute {
  label: "Discord" | "Twitch";
  tooltip: string;
}

/**
 * Куда уйдёт сообщение цели.
 *
 * Повторяет серверный `SteamRoutePolicy.NeedsVoiceCheck`: Discord-маршрут
 * возможен только когда заданы и Discord user id цели, и гильдия с каналом
 * стримера. Без любой из трёх частей сообщение уходит в Twitch — и подсказка
 * перечисляет, чего не хватает.
 */
export function describeTargetRoute(
  target: SteamTargetDto,
  streamer: SteamStreamerDto
): TargetRoute {
  const missing: string[] = [];

  if (!target.discordUserId?.trim()) {
    missing.push("Discord user ID цели");
  }

  if (!streamer.discordGuildId?.trim()) {
    missing.push("Discord-сервер стримера");
  }

  if (!streamer.discordChannelId?.trim()) {
    missing.push("Discord-канал стримера");
  }

  if (missing.length > 0) {
    return {
      label: "Twitch",
      tooltip: `Не задано: ${missing.join(", ")}. Сообщение уйдёт в Twitch.`,
    };
  }

  return {
    label: "Discord",
    tooltip: `Discord: канал ${streamer.discordChannelId}. Вне голосового канала сообщение уйдёт в Twitch.`,
  };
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
