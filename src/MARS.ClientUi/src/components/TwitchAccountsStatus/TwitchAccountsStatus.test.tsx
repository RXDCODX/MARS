import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({
  status: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TwitchAuth", () => ({
  TwitchAuth: class {
    twitchAuthStatusList = api.status;
  },
}));

import TwitchAccountsStatus from "./TwitchAccountsStatus";

const status = {
  isChatConnected: true,
  isEventSubConnected: true,
  joinedChannels: "c",
  lastConnectedAt: null,
  lastDisconnectedAt: null,
  lastDisconnectReason: null,
  reconnectAttempts: 0,
  isReconnecting: false,
  hasToken: true,
  tokenWhenCreated: null,
  tokenExpiresIn: null,
  isTokenExpired: false,
  owner: {
    accountKind: "Owner",
    accountId: "1",
    login: "rxdcodx",
    displayName: "rxdcodx",
    hasToken: true,
    isTokenValid: true,
    needsReauth: false,
    createdAt: "2026-01-01T10:00:00.000Z",
    expiresAt: "2026-03-01T10:00:00.000Z",
  },
  bot: {
    accountKind: "Bot",
    accountId: "2",
    login: "catisaai",
    displayName: "catisaai",
    hasToken: false,
    isTokenValid: false,
    needsReauth: false,
    createdAt: null,
    expiresAt: null,
  },
  activeChatAccount: "owner",
  isChatFallback: true,
};

const renderComponent = (pollMs?: number) =>
  render(
    <Providers>
      <MemoryRouter>
        <TwitchAccountsStatus pollMs={pollMs} />
      </MemoryRouter>
    </Providers>
  );

describe("TwitchAccountsStatus", () => {
  beforeEach(() => {
    api.status.mockReset();
    api.status.mockResolvedValue({ data: { result: status } });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders both account statuses and fallback warning", async () => {
    renderComponent();

    expect(
      await screen.findByTestId("twitch-account-owner")
    ).toBeTruthy();
    expect(screen.getByTestId("twitch-account-bot")).toBeTruthy();
    expect(screen.getByTestId("twitch-account-owner-name")).toHaveTextContent(
      "rxdcodx"
    );
    expect(screen.getByTestId("twitch-account-bot-name")).toHaveTextContent(
      "catisaai"
    );
    expect(
      screen.getByTestId("twitch-chat-fallback-warning")
    ).toHaveTextContent("Бот не авторизован");
    expect(screen.getByText("Активный чат: owner")).toBeTruthy();
  });

  it("shows token validity tags", async () => {
    renderComponent();
    await screen.findByTestId("twitch-account-owner");
    expect(
      screen.getByTestId("twitch-account-owner-token-tag")
    ).toHaveTextContent("Действителен");
    expect(
      screen.getByTestId("twitch-account-bot-token-tag")
    ).toHaveTextContent("Нет");
  });

  it("shows a warning when a later poll fails after data was loaded", async () => {
    api.status
      .mockResolvedValueOnce({ data: { result: status } })
      .mockRejectedValueOnce(new Error("Статус недоступен"));
    renderComponent(10);

    expect(
      await screen.findByTestId("twitch-account-owner")
    ).toBeTruthy();
    expect(
      await screen.findByTestId("twitch-accounts-status-error")
    ).toHaveTextContent("Статус недоступен");
    expect(screen.getByTestId("twitch-account-owner")).toBeTruthy();
  });
});
