import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type {
  SteamAccountDto,
  SteamStreamerDto,
  SteamTargetDto,
  SteamTargetStateDto,
} from "@/shared/api/steam";

import { Providers } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  getAccount: vi.fn(),
  listStreamers: vi.fn(),
  getState: vi.fn(),
}));

vi.mock("@/shared/api/steam", () => ({
  steamApi: {
    getAccount: mocks.getAccount,
    listStreamers: mocks.listStreamers,
    getState: mocks.getState,
  },
}));

vi.mock("./store/useSteamHub", () => ({
  useSteamHub: () => undefined,
}));

import { useSteamStore } from "./store/useSteamStore";
import SteamPage from "./SteamPage";

const account: SteamAccountDto = {
  id: 1,
  steamId64: "76561198000000000",
  accountName: "pyro",
  createdAtUtc: "2026-01-01T00:00:00Z",
  lastLogonAtUtc: "2026-01-02T00:00:00Z",
  lastError: null,
  hasRefreshToken: true,
};

const longTemplate =
  "🎮 {game}: лобби открыто — {link} · участников {members}/{max} · роль {role} · статус {status} · id {lobbyId} · appid {appid}";

const target: SteamTargetDto = {
  id: 10,
  streamerId: 1,
  steamId64: "76561198000000001",
  discordUserId: null,
  appIds: [730, 440],
  isEnabled: true,
  messageTemplate: longTemplate,
  sendNonJoinableLobbies: true,
  lastAppId: null,
  lastLobbyId: null,
  lastDestination: null,
  updatedAtUtc: "2026-01-01T00:00:00Z",
};

const streamer: SteamStreamerDto = {
  id: 1,
  twitchLogin: "pyro",
  twitchId: null,
  discordGuildId: "1",
  discordChannelId: "2",
  isEnabled: true,
  createdAtUtc: "2026-01-01T00:00:00Z",
  updatedAtUtc: "2026-01-01T00:00:00Z",
  targets: [target],
};

const state: SteamTargetStateDto = {
  targetId: 10,
  steamId64: target.steamId64,
  streamerTwitchLogin: "pyro",
  appId: 730,
  lobbyId: "123",
  status: "в лобби",
  updatedAtUtc: "2026-01-01T00:00:00Z",
};

const renderPage = () =>
  render(
    <Providers>
      <SteamPage />
    </Providers>
  );

const resetStore = () => {
  useSteamStore.setState({
    account: null,
    streamers: [],
    targetStates: {},
    isLoading: true,
    error: null,
    qrChallengeUrl: null,
    qrStatus: null,
    loginStatus: null,
  });
};

describe("SteamPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    resetStore();
    mocks.getAccount.mockResolvedValue(null);
    mocks.listStreamers.mockResolvedValue([]);
    mocks.getState.mockResolvedValue([]);
  });

  it("показывает отключённый аккаунт и пустые списки", async () => {
    renderPage();

    expect(await screen.findByText("Не подключён")).toBeInTheDocument();
    expect(await screen.findByText(/Стримеров пока нет/)).toBeInTheDocument();
    expect(screen.getByText(/Цели появятся/)).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: /Получить QR-код/ })
    ).toBeInTheDocument();
  });

  it("показывает ошибку загрузки и повтор", async () => {
    mocks.listStreamers.mockRejectedValue(new Error("сервис недоступен"));

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить данные Steam")
    ).toBeInTheDocument();
    expect(screen.getByText("сервис недоступен")).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Повторить" })
    ).toBeInTheDocument();
  });

  it("показывает подключённый аккаунт, цели и живой статус", async () => {
    mocks.getAccount.mockResolvedValue(account);
    mocks.listStreamers.mockResolvedValue([streamer]);
    mocks.getState.mockResolvedValue([state]);

    renderPage();

    expect(await screen.findByText("Подключён")).toBeInTheDocument();
    expect(screen.getByText(/Аккаунт подключён/)).toBeInTheDocument();
    expect((await screen.findAllByText("pyro")).length).toBeGreaterThan(0);
    expect(screen.getByText("В лобби")).toBeInTheDocument();
    expect(screen.getByText("730, 440")).toBeInTheDocument();
    expect(screen.getByText(longTemplate)).toBeInTheDocument();
  });

  it("показывает SteamID64, а без него — что он уточняется", async () => {
    mocks.getAccount.mockResolvedValue({ ...account, steamId64: null });

    const first = renderPage();

    expect(
      await screen.findByText("уточняется после входа")
    ).toBeInTheDocument();
    expect(screen.queryByText("null")).not.toBeInTheDocument();

    first.unmount();
    resetStore();

    mocks.getAccount.mockResolvedValue(account);
    renderPage();

    expect(await screen.findByText("76561198000000000")).toBeInTheDocument();
    expect(
      screen.queryByText("уточняется после входа")
    ).not.toBeInTheDocument();
  });

  it("показывает ошибку аккаунта из LastError", async () => {
    mocks.getAccount.mockResolvedValue({
      ...account,
      lastError: "Steam недоступен",
    });

    renderPage();

    expect(
      await screen.findByText("Steam сообщает об ошибке входа")
    ).toBeInTheDocument();
    expect(screen.getByText(/Steam недоступен/)).toBeInTheDocument();
    expect(screen.getByText("Сбой входа")).toBeInTheDocument();
  });
});
