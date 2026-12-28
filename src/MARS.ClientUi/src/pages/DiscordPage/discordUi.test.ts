/* eslint-disable unicorn/no-null -- DTO API Discord содержат null для отсутствующих значений */
import { describe, expect, it } from "vitest";

import {
  describeDiscordGatewayState,
  describeDiscordHealthState,
  discordChannelIdError,
  formatDiscordDateTime,
  formatDiscordDisconnectReason,
  groupDiscordChannels,
  isValidDiscordChannelId,
} from "./discordUi";

describe("discordUi", () => {
  it("валидирует положительный ulong для ID канала", () => {
    expect(isValidDiscordChannelId("1234567890123456789")).toBe(true);
    expect(isValidDiscordChannelId(" 42 ")).toBe(true);
    expect(isValidDiscordChannelId("0")).toBe(false);
    expect(isValidDiscordChannelId("000")).toBe(false);
    expect(isValidDiscordChannelId("-1")).toBe(false);
    expect(isValidDiscordChannelId("12a")).toBe(false);
    expect(isValidDiscordChannelId("18446744073709551615")).toBe(true);
    expect(isValidDiscordChannelId("18446744073709551616")).toBe(false);
    expect(discordChannelIdError("")).toBeNull();
    expect(discordChannelIdError(" ".repeat(3))).toBeNull();
    expect(discordChannelIdError("123")).toBeNull();
  });

  it("переводит состояния gateway и проверки в русские подписи с тоном", () => {
    expect(describeDiscordGatewayState("Connected")).toEqual({
      label: "Подключено",
      tone: "success",
    });
    expect(describeDiscordGatewayState("Faulted").tone).toBe("error");
    expect(describeDiscordGatewayState(undefined, true).label).toBe(
      "Подключено"
    );
    expect(describeDiscordGatewayState(undefined, false).label).toBe(
      "Отключено"
    );
    expect(describeDiscordGatewayState("Unknown", true).label).toBe(
      "Подключено"
    );

    expect(describeDiscordHealthState("Disabled", false).label).toBe(
      "Выключена"
    );
    expect(describeDiscordHealthState("ConfigError").tone).toBe("error");
    expect(describeDiscordHealthState("Idle").label).toBe(
      "Ожидание подключения"
    );
    expect(describeDiscordHealthState("Checking").label).toBe("Проверка идёт");
    expect(describeDiscordHealthState("Succeeded").tone).toBe("success");
    expect(describeDiscordHealthState("Failed").label).toBe("Ошибка");
    expect(describeDiscordHealthState(undefined, true)).toEqual({
      label: "Нет данных",
      tone: "neutral",
    });
    expect(describeDiscordHealthState(undefined, false).label).toBe(
      "Выключена"
    );
  });

  it("форматирует даты, причины обрыва и группирует каналы", () => {
    expect(formatDiscordDateTime(undefined)).toBe("—");
    expect(formatDiscordDateTime("not-a-date")).toBe("—");
    expect(formatDiscordDateTime("2026-12-28T10:00:00Z")).not.toBe("—");

    expect(formatDiscordDisconnectReason("heartbeat-timeout")).toBe(
      "heartbeat не приходил"
    );
    expect(formatDiscordDisconnectReason("probe-timeout")).toBe(
      "таймаут проверки техканала"
    );
    expect(formatDiscordDisconnectReason("custom")).toBe("custom");
    expect(formatDiscordDisconnectReason(null)).toBe("—");

    expect(
      groupDiscordChannels([
        { id: "1", title: "Guild A / #general" },
        { id: "2", title: "Guild A / #alerts" },
        { id: "3", title: "Guild B / #chat" },
        { id: "4", title: "Без гильдии" },
      ])
    ).toEqual([
      {
        label: "Guild A",
        options: [
          { value: "1", label: "#general" },
          { value: "2", label: "#alerts" },
        ],
      },
      {
        label: "Guild B",
        options: [{ value: "3", label: "#chat" }],
      },
      {
        label: "Каналы",
        options: [{ value: "4", label: "Без гильдии" }],
      },
    ]);
  });
});
