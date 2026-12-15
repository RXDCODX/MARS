import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const bridgeData = vi.hoisted(() => ({
  bindings: [] as Array<Record<string, unknown>>,
  states: [] as Array<Record<string, unknown>>,
  telegramChannels: [] as Array<Record<string, unknown>>,
  discordChannels: [] as Array<Record<string, unknown>>,
}));

vi.mock("@/shared/api/http-clients/TelegramDiscordBridge", () => ({
  TelegramDiscordBridge: class {
    telegramDiscordBridgeBindingsList = async () => ({
      data: { data: bridgeData.bindings },
    });
    telegramDiscordBridgeStatesList = async () => ({
      data: { data: bridgeData.states },
    });
    telegramDiscordBridgeTelegramChannelsList = async () => ({
      data: { data: bridgeData.telegramChannels },
    });
    telegramDiscordBridgeDiscordChannelsList = async () => ({
      data: { data: bridgeData.discordChannels },
    });
    telegramDiscordBridgeBindingsCreate = vi.fn();
    telegramDiscordBridgeBindingsDelete = vi.fn();
    telegramDiscordBridgeBindingsEnabledUpdate = vi.fn();
  },
}));

import TelegramDiscordBridgePage from "./TelegramDiscordBridgePage";

const renderPage = () =>
  render(
    <Providers>
      <TelegramDiscordBridgePage />
    </Providers>
  );

describe("TelegramDiscordBridgePage", () => {
  beforeEach(() => {
    bridgeData.bindings = [];
    bridgeData.states = [];
    bridgeData.telegramChannels = [];
    bridgeData.discordChannels = [];
  });

  it("renders the page heading and empty sections", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Мост Telegram ↔ Discord",
        level: 1,
      })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Привязки", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Состояние каналов", level: 2 })
    ).toBeTruthy();
  });

  it("renders bindings with resolved channel names", async () => {
    bridgeData.telegramChannels = [{ id: 10, title: "Тестовый канал" }];
    bridgeData.discordChannels = [
      {
        id: "20",
        name: "general",
        guildId: "1",
        guildName: "Тестовый сервер",
      },
    ];
    bridgeData.bindings = [
      {
        id: "b-1",
        telegramChannelId: 10,
        discordChannelId: "20",
        isEnabled: true,
        createdAtUtc: "2026-12-06T00:00:00Z",
        updatedAtUtc: "2026-12-06T00:00:00Z",
      },
    ];

    renderPage();

    expect(await screen.findByText(/Тестовый канал/)).toBeTruthy();
    expect(screen.getByText(/Тестовый сервер \/ #general/)).toBeTruthy();
    expect(screen.getByText("Включена")).toBeTruthy();
  });
});

describe("TelegramDiscordBridgePage (фильтры и состояния)", () => {
  beforeEach(() => {
    bridgeData.bindings = [
      {
        id: "b-1",
        telegramChannelId: 10,
        discordChannelId: "20",
        isEnabled: true,
        createdAtUtc: "2026-12-06T00:00:00Z",
        updatedAtUtc: "2026-12-06T00:00:00Z",
      },
    ];
    bridgeData.states = [
      {
        telegramChannelId: 10,
        lastProcessedMessageId: "777",
        lastUpdatedUtc: "2026-12-06T00:00:00Z",
      },
      {
        telegramChannelId: 99,
        lastProcessedMessageId: "888",
        lastUpdatedUtc: "2026-12-06T00:00:00Z",
      },
    ];
    bridgeData.telegramChannels = [{ id: 10, title: "Тестовый канал" }];
    bridgeData.discordChannels = [
      {
        id: "20",
        name: "general",
        guildId: "1",
        guildName: "Тестовый сервер",
      },
    ];
  });

  it("фильтр привязок скрывает неподходящие строки и показывает пустое состояние", async () => {
    renderPage();
    await screen.findByText(/Тестовый канал/);

    fireEvent.change(screen.getByLabelText("Поиск привязок"), {
      target: { value: "несуществующее" },
    });

    expect(
      await screen.findByText("Привязки по фильтру не найдены")
    ).toBeTruthy();
    expect(screen.queryByText(/Тестовый сервер/)).toBeNull();

    fireEvent.change(screen.getByLabelText("Поиск привязок"), {
      target: { value: "" },
    });

    expect(await screen.findByText(/Тестовый сервер \/ #general/)).toBeTruthy();
  });

  it("рендерит состояния каналов и фильтрует их по ID Telegram", async () => {
    renderPage();
    await screen.findByText("777");

    expect(screen.getByText("888")).toBeTruthy();
    expect(screen.getAllByText("10").length).toBeGreaterThan(0);

    fireEvent.change(screen.getByLabelText("Поиск по ID Telegram-канала"), {
      target: { value: "99" },
    });

    expect(screen.queryByText("777")).toBeNull();
    expect(screen.getByText("888")).toBeTruthy();
  });

  it("кнопка создания моста открывает форму", async () => {
    renderPage();
    await screen.findByText(/Тестовый канал/);

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));

    expect(await screen.findByText(/Выберите Telegram-канал/)).toBeTruthy();
  });
});
