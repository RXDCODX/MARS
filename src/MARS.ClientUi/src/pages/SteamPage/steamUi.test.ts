import { describe, expect, it } from "vitest";

import type {
  SteamAccountDto,
  SteamLoginStatusDto,
  SteamStreamerDto,
  SteamTargetCheckDto,
  SteamTargetDto,
} from "@/shared/api/steam";

import {
  collectTargets,
  describeAccount,
  describeTargetCheck,
  describeTargetRoute,
  describeTargetStatus,
  formatAppIds,
  guardHint,
  isDiscordUserId,
  isSteamId64,
  isTargetNotFriends,
  parseAppIds,
  parseGuardMessage,
} from "./steamUi";

const account = (
  overrides: Partial<SteamAccountDto> = {}
): SteamAccountDto => ({
  id: 1,
  steamId64: "76561198000000000",
  accountName: "pyro",
  createdAtUtc: "2026-01-01T00:00:00Z",
  lastLogonAtUtc: null,
  lastError: null,
  hasRefreshToken: true,
  ...overrides,
});

const target = (overrides: Partial<SteamTargetDto> = {}): SteamTargetDto => ({
  id: 10,
  streamerId: 1,
  steamId64: "76561198000000001",
  discordUserId: null,
  appIds: [730],
  isEnabled: true,
  messageTemplate: null,
  sendNonJoinableLobbies: true,
  lastAppId: null,
  lastLobbyId: null,
  lastDestination: null,
  updatedAtUtc: "2026-01-01T00:00:00Z",
  ...overrides,
});

const streamer = (
  overrides: Partial<SteamStreamerDto> = {}
): SteamStreamerDto => ({
  id: 1,
  twitchLogin: "pyro",
  twitchId: null,
  discordGuildId: null,
  discordChannelId: null,
  isEnabled: true,
  createdAtUtc: "2026-01-01T00:00:00Z",
  updatedAtUtc: "2026-01-01T00:00:00Z",
  targets: [],
  ...overrides,
});

describe("parseAppIds", () => {
  it("разбирает список через запятую, пробел и точку с запятой", () => {
    expect(parseAppIds("730, 440; 570 730")).toEqual([730, 440, 570]);
  });

  it("возвращает пустой список для пустой строки", () => {
    expect(parseAppIds("  ")).toEqual([]);
  });

  it("отбрасывает повторы", () => {
    expect(parseAppIds("730,730,730")).toEqual([730]);
  });

  it("сообщает, какое значение не является appid", () => {
    expect(() => parseAppIds("730, лобби")).toThrow(
      "«лобби» не похоже на appid"
    );
    expect(() => parseAppIds("0")).toThrow("«0» не похоже на appid");
    expect(() => parseAppIds("-5")).toThrow("«-5» не похоже на appid");
  });
});

describe("formatAppIds", () => {
  it("склеивает список для поля ввода", () => {
    expect(formatAppIds([730, 440])).toBe("730, 440");
  });
});

describe("describeAccount", () => {
  it("без аккаунта — не подключён", () => {
    expect(describeAccount(null).kind).toBe("disconnected");
  });

  it("без refresh token — нужен вход", () => {
    expect(describeAccount(account({ hasRefreshToken: false })).kind).toBe(
      "login-required"
    );
  });

  it("с последней ошибкой — degraded", () => {
    const state = describeAccount(account({ lastError: "Steam недоступен" }));

    expect(state.kind).toBe("degraded");
    expect(state.label).toBe("Сбой входа");
  });

  it("с токеном и без ошибки — подключён", () => {
    expect(describeAccount(account()).kind).toBe("connected");
  });
});

describe("describeTargetStatus", () => {
  it("знает состояния сервиса", () => {
    expect(describeTargetStatus("в лобби").text).toBe("В лобби");
    expect(describeTargetStatus("не в лобби").text).toBe("Не в лобби");
  });

  it("«не в друзьях» подсвечивает ошибку конфигурации", () => {
    const status = describeTargetStatus("не в друзьях");

    expect(status.text).toBe("Не в друзьях");
    expect(status.color).toBe("warning");
    expect(status.tooltip).toContain("добавить бота в друзья Steam");
  });

  it("«steam офлайн» — нейтральное состояние", () => {
    const status = describeTargetStatus("steam офлайн");

    expect(status.text).toBe("Steam офлайн");
    expect(status.color).toBe("default");
  });

  it("показывает незнакомое состояние как есть", () => {
    expect(describeTargetStatus("в игре").text).toBe("в игре");
  });

  it("без состояния — нет данных", () => {
    expect(describeTargetStatus(undefined).text).toBe("Нет данных");
  });
});

const check = (
  code: string,
  overrides: Partial<SteamTargetCheckDto> = {}
): SteamTargetCheckDto => ({
  isOk: code === "ok",
  code,
  message: `сообщение ${code}`,
  ...overrides,
});

describe("describeTargetCheck", () => {
  it("без проверки — нет данных", () => {
    const result = describeTargetCheck(undefined);

    expect(result).toEqual({
      color: "default",
      text: "Нет данных",
      tooltip: "Нет данных",
    });
  });

  it("успешная проверка — зелёная точка с текстом сервера", () => {
    const result = describeTargetCheck(check("ok"));

    expect(result.color).toBe("success");
    expect(result.text).toBe("сообщение ok");
    expect(result.tooltip).toContain("presence");
  });

  it("ошибки подсвечиваются красным и объясняют причину", () => {
    const cases: Array<[string, string]> = [
      ["account-offline", "Войдите Steam-аккаунтом"],
      ["not-friend", "друзьях у бот-аккаунта"],
      ["presence-missing", "не прислал данные"],
      ["target-offline", "Невидимка"],
      ["untracked-game", "appid"],
    ];

    for (const [code, expected] of cases) {
      const result = describeTargetCheck(check(code));

      expect(result.color).toBe("error");
      expect(result.text).toBe(`сообщение ${code}`);
      expect(result.tooltip).toContain(expected);
    }
  });

  it("незнакомый код отдаёт сообщение сервера как подсказку", () => {
    const result = describeTargetCheck(check("new-code"));

    expect(result.color).toBe("error");
    expect(result.tooltip).toBe("сообщение new-code");
  });
});

describe("isTargetNotFriends", () => {
  it("узнаёт статус «не в друзьях» без учёта регистра и пробелов", () => {
    expect(isTargetNotFriends("не в друзьях")).toBe(true);
    expect(isTargetNotFriends("  Не В Друзьях  ")).toBe(true);
  });

  it("не срабатывает для других статусов и пустого значения", () => {
    expect(isTargetNotFriends("в лобби")).toBe(false);
    expect(isTargetNotFriends("не в лобби")).toBe(false);
    expect(isTargetNotFriends("")).toBe(false);
    expect(isTargetNotFriends(undefined)).toBe(false);
  });
});

describe("describeTargetRoute", () => {
  it("Discord, когда заданы id цели и гильдия с каналом стримера", () => {
    const route = describeTargetRoute(
      target({ discordUserId: "123456789012345678" }),
      streamer({
        discordGuildId: "223456789012345678",
        discordChannelId: "323456789012345678",
      })
    );

    expect(route.label).toBe("Discord");
    expect(route.tooltip).toContain("323456789012345678");
  });

  it("Twitch и перечисляет недостающие привязки", () => {
    const route = describeTargetRoute(
      target({ discordUserId: null }),
      streamer({
        discordGuildId: "223456789012345678",
        discordChannelId: null,
      })
    );

    expect(route.label).toBe("Twitch");
    expect(route.tooltip).toContain("Discord user ID цели");
    expect(route.tooltip).toContain("Discord-канал стримера");
    expect(route.tooltip).not.toContain("Discord-сервер стримера");
  });
});

describe("parseGuardMessage", () => {
  it("разбирает тип кода и домен почты из message", () => {
    const status: SteamLoginStatusDto = {
      status: "guard-required",
      steamId64: null,
      accountName: null,
      message: "email|example.com",
    };

    expect(parseGuardMessage(status)).toEqual({
      codeType: "email",
      emailDomain: "example.com",
    });
  });

  it("без домена оставляет только тип кода", () => {
    const status: SteamLoginStatusDto = {
      status: "guard-required",
      steamId64: null,
      accountName: null,
      message: "device|",
    };

    expect(parseGuardMessage(status)).toEqual({
      codeType: "device",
      emailDomain: null,
    });
  });

  it("не считает guard-required любой другой исход", () => {
    const status: SteamLoginStatusDto = {
      status: "pending",
      steamId64: null,
      accountName: null,
      message: null,
    };

    expect(parseGuardMessage(status)).toBeNull();
    expect(parseGuardMessage(null)).toBeNull();
  });

  it("подсказывает, откуда взять код", () => {
    expect(
      guardHint({ codeType: "email", emailDomain: "example.com" })
    ).toContain("example.com");
    expect(guardHint({ codeType: "device", emailDomain: null })).toContain(
      "приложения Steam"
    );
  });
});

describe("isDiscordUserId", () => {
  it("принимает снежинку из 17–20 цифр", () => {
    expect(isDiscordUserId("12345678901234567")).toBe(true);
    expect(isDiscordUserId("123456789012345678")).toBe(true);
    expect(isDiscordUserId("12345678901234567890")).toBe(true);
    expect(isDiscordUserId(" 123456789012345678 ")).toBe(true);
  });

  it("отвергает пустое значение, короткие и длинные id", () => {
    expect(isDiscordUserId("")).toBe(false);
    expect(isDiscordUserId("1234567890123456")).toBe(false);
    expect(isDiscordUserId("123456789012345678901")).toBe(false);
  });

  it("отвергает буквы и разделители", () => {
    expect(isDiscordUserId("user-123456789012345")).toBe(false);
    expect(isDiscordUserId("1234 5678 9012 3456")).toBe(false);
  });
});

describe("isSteamId64", () => {
  it("принимает 17 цифр и отвергает остальное", () => {
    expect(isSteamId64("76561198000000000")).toBe(true);
    expect(isSteamId64(" 76561198000000000 ")).toBe(true);
    expect(isSteamId64("7656119800000000")).toBe(false);
    expect(isSteamId64("https://steamcommunity.com/id/pyro")).toBe(false);
  });
});

describe("collectTargets", () => {
  it("собирает цели всех стримеров с их владельцем", () => {
    const rows = collectTargets([
      streamer({ id: 1, twitchLogin: "pyro", targets: [target()] }),
      streamer({
        id: 2,
        twitchLogin: "miku",
        targets: [target({ id: 11 })],
      }),
    ]);

    expect(rows.map(row => row.streamer.twitchLogin)).toEqual(["pyro", "miku"]);
    expect(rows.map(row => row.target.id)).toEqual([10, 11]);
  });
});
