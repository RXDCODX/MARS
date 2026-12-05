import { render, screen } from "@testing-library/react";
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
