/* eslint-disable unicorn/no-null -- DTO API Discord содержат null для отсутствующих значений */
import type {
  DiscordGatewayState,
  DiscordHealthCheckState,
} from "@/shared/api/manual/discord";
import type { ChatOptionDto } from "@/shared/api/manual/linkRules";

export type DiscordTone = "success" | "warning" | "error" | "neutral";

export interface DiscordStateView {
  label: string;
  tone: DiscordTone;
}

/** Максимум `ulong` в .NET — сервер принимает ID канала как положительный ulong. */
const MAX_DISCORD_CHANNEL_ID = 18_446_744_073_709_551_615n;
const DIGITS_ONLY = /^\d+$/;

const CHANNEL_ID_FORMAT_ERROR =
  "ID канала должен состоять только из цифр без пробелов и знаков.";
const CHANNEL_ID_ZERO_ERROR = "ID канала должен быть больше нуля.";
const CHANNEL_ID_TOO_LARGE_ERROR =
  "ID канала слишком большой: максимум 18 446 744 073 709 551 615.";

/** Ошибка формата ID; `null` для пустой строки и корректного значения. */
export function discordChannelIdError(value: string): string | null {
  const trimmed = value.trim();
  if (!trimmed) return null;
  if (!DIGITS_ONLY.test(trimmed)) return CHANNEL_ID_FORMAT_ERROR;

  const parsed = BigInt(trimmed);
  if (parsed === 0n) return CHANNEL_ID_ZERO_ERROR;
  if (parsed > MAX_DISCORD_CHANNEL_ID) return CHANNEL_ID_TOO_LARGE_ERROR;
  return null;
}

export function isValidDiscordChannelId(value: string): boolean {
  const trimmed = value.trim();
  return trimmed.length > 0 && discordChannelIdError(trimmed) === null;
}

const DATE_TIME_FORMATTER = new Intl.DateTimeFormat("ru-RU", {
  dateStyle: "short",
  timeStyle: "medium",
});

export function formatDiscordDateTime(value?: string | null): string {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return DATE_TIME_FORMATTER.format(date);
}

const DISCONNECT_REASONS: Record<string, string> = {
  "heartbeat-timeout": "heartbeat не приходил",
  "session-not-connected": "сессия gateway не активна",
  "token-unauthorized": "токен Discord отклонён",
  "token-missing": "токен Discord не задан",
  "probe-timeout": "таймаут проверки техканала",
};

export function formatDiscordDisconnectReason(reason?: string | null): string {
  const trimmed = reason?.trim();
  if (!trimmed) return "—";
  return DISCONNECT_REASONS[trimmed] ?? trimmed;
}

const GATEWAY_STATES: Record<DiscordGatewayState, DiscordStateView> = {
  Connected: { label: "Подключено", tone: "success" },
  Connecting: { label: "Подключение…", tone: "warning" },
  Reconnecting: { label: "Переподключение", tone: "warning" },
  Faulted: { label: "Ошибка", tone: "error" },
  Disconnected: { label: "Отключено", tone: "error" },
};

export function describeDiscordGatewayState(
  state: DiscordGatewayState | string | null | undefined,
  isConnected?: boolean
): DiscordStateView {
  if (state && Object.hasOwn(GATEWAY_STATES, state)) {
    return GATEWAY_STATES[state as DiscordGatewayState];
  }

  return isConnected ? GATEWAY_STATES.Connected : GATEWAY_STATES.Disconnected;
}

const HEALTH_STATES: Record<DiscordHealthCheckState, DiscordStateView> = {
  Disabled: { label: "Выключена", tone: "neutral" },
  ConfigError: { label: "Ошибка настройки", tone: "error" },
  Idle: { label: "Ожидание подключения", tone: "neutral" },
  Checking: { label: "Проверка идёт", tone: "warning" },
  Succeeded: { label: "Успешно", tone: "success" },
  Failed: { label: "Ошибка", tone: "error" },
};

export function describeDiscordHealthState(
  state: DiscordHealthCheckState | string | null | undefined,
  isConfigured?: boolean
): DiscordStateView {
  if (state && Object.hasOwn(HEALTH_STATES, state)) {
    return HEALTH_STATES[state as DiscordHealthCheckState];
  }

  return isConfigured === false
    ? HEALTH_STATES.Disabled
    : { label: "Нет данных", tone: "neutral" };
}

export interface DiscordChannelOption {
  value: string;
  label: string;
}

export interface DiscordChannelGroup {
  label: string;
  options: DiscordChannelOption[];
}

function splitChannelTitle(title: string): {
  guild: string;
  channel: string;
} {
  const separator = " / #";
  const index = title.indexOf(separator);
  if (index <= 0) {
    return { guild: "Каналы", channel: title };
  }

  return {
    guild: title.slice(0, index).trim(),
    channel: `#${title.slice(index + separator.length).trim()}`,
  };
}

/**
 * Сервер отдаёт канал подписью `Гильдия / #канал`. Группируем по гильдии,
 * чтобы длинный список оставался читаемым, а поиск шёл по имени канала.
 */
export function groupDiscordChannels(
  channels: readonly ChatOptionDto[]
): DiscordChannelGroup[] {
  const groups = new Map<string, DiscordChannelOption[]>();

  for (const channel of channels) {
    const { guild, channel: channelName } = splitChannelTitle(channel.title);
    const options = groups.get(guild) ?? [];
    options.push({ value: channel.id, label: channelName });
    groups.set(guild, options);
  }

  const result: DiscordChannelGroup[] = [];
  for (const [label, options] of groups) {
    result.push({ label, options });
  }

  return result;
}
