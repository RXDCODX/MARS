/**
 * Распаковка вайфу-событий из содержимого ветки `oneof`.
 *
 * Формы взяты с провода, а не из `telegramus.proto`: имена полей в них
 * различаются. `AddMarsSignalR` выставляет `PropertyNamingPolicy =
 * JsonNamingPolicy.CamelCase`, поэтому proto-поле `display_name` приходит как
 * `displayName`. Читать proto-имена — значит получать пустую строку, и читатель
 * не поймёт почему: свойство на месте, значение не то.
 *
 * Состав веток:
 *
 * - `WaifuRollEvent`: `waifu`, `husband` (данные зрителя в `husband.twitchUser`);
 * - `AddNewWaifuEvent`: `waifu`, `user`, `displayName`, `color`;
 * - `ShowCurrentWifeEvent` и `MergeWaifuEvent`: `waifu`, `husband`
 *   (`husband.twitchUser`).
 *
 * Раньше распаковка ждала `host` и `twitchUser`, которых в протоколе нет
 * вовсе: имя зрителя бралось как `host?.twitchUser?.displayName`, то есть всегда
 * было пустой строкой, и подпись под вайфу не появлялась ни разу.
 *
 * Вынесено отдельным модулем, а не внутрь стора: разбор формы проверяется тестом
 * напрямую, без поднятия zustand и без заглушек.
 */

/** `WaifuInfo` на проводе: четыре поля, а не полная сущность вайфу. */
export interface WaifuInfoWire {
  id?: string;
  name?: string;
  imageUrl?: string;
  source?: string;
}

/** `TwitchUser` на проводе в вайфу-событиях. */
export interface TwitchUserWire {
  displayName?: string;
  profileImageUrl?: string;
  chatColor?: string;
}

/** `HusbandInfo` на проводе. */
export interface HusbandInfoWire {
  id?: string;
  displayName?: string;
  avatarUrl?: string;
  twitchUser?: TwitchUserWire | null;
}

export interface WaifuRollUnpacked {
  waifu: WaifuInfoWire | null;
  husband: HusbandInfoWire | null;
  user: TwitchUserWire | null;
  displayName: string;
  color: string;
}

export interface WaifuHusbandUnpacked {
  waifu: WaifuInfoWire | null;
  husband: HusbandInfoWire | null;
  color: string;
}

const asRecord = (payload: unknown): Record<string, unknown> =>
  payload !== null && typeof payload === "object" && !Array.isArray(payload)
    ? (payload as Record<string, unknown>)
    : {};

const asString = (value: unknown): string =>
  typeof value === "string" ? value : "";

const firstNonEmpty = (...values: unknown[]): string => {
  for (const value of values) {
    if (typeof value === "string" && value.trim().length > 0) {
      return value;
    }
  }
  return "";
};

/** Распаковка ветки, где зритель назван по имени. */
export function unpackWaifuRoll(payload: unknown): WaifuRollUnpacked {
  const branch = asRecord(payload);
  const waifu = branch.waifu;
  const husband = branch.husband;
  const husbandRecord =
    husband !== null && typeof husband === "object" && !Array.isArray(husband)
      ? (husband as Record<string, unknown>)
      : {};
  const twitchUser = husbandRecord.twitchUser;
  const twitchUserRecord =
    twitchUser !== null &&
    typeof twitchUser === "object" &&
    !Array.isArray(twitchUser)
      ? (twitchUser as Record<string, unknown>)
      : {};
  const user = branch.user;
  const userRecord =
    user !== null && typeof user === "object" && !Array.isArray(user)
      ? (user as Record<string, unknown>)
      : {};

  return {
    waifu:
      waifu !== null && typeof waifu === "object" && !Array.isArray(waifu)
        ? (waifu as WaifuInfoWire)
        : null,
    husband:
      husband !== null && typeof husband === "object" && !Array.isArray(husband)
        ? (husband as HusbandInfoWire)
        : null,
    user:
      user !== null && typeof user === "object" && !Array.isArray(user)
        ? (user as TwitchUserWire)
        : null,
    // AddNewWaifuEvent несёт displayName/color наверху и user; WaifuRollEvent —
    // под husband.twitchUser. Берём первое непустое, чтобы оба сценария работали.
    displayName: firstNonEmpty(
      branch.displayName,
      twitchUserRecord.displayName,
      userRecord.displayName
    ),
    color: firstNonEmpty(
      branch.color,
      twitchUserRecord.chatColor,
      userRecord.chatColor
    ),
  };
}

/** Распаковка ветки, где зритель приходит объектом `husband`. */
export function unpackWaifuHusband(payload: unknown): WaifuHusbandUnpacked {
  const branch = asRecord(payload);
  const waifu = branch.waifu;
  const husband = branch.husband;

  return {
    waifu:
      waifu !== null && typeof waifu === "object" && !Array.isArray(waifu)
        ? (waifu as WaifuInfoWire)
        : null,
    husband:
      husband !== null && typeof husband === "object" && !Array.isArray(husband)
        ? (husband as HusbandInfoWire)
        : null,
    color: asString(branch.color),
  };
}
