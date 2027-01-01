import { beforeEach, describe, expect, it, vi } from "vitest";

import {
  type SteamAccountDto,
  steamApi,
  type SteamStreamerDto,
  type SteamTargetDto,
  type SteamTargetStateDto,
} from "@/shared/api/steam";

import { useSteamStore } from "./useSteamStore";

vi.mock("@/shared/api/steam", () => ({
  steamApi: {
    getAccount: vi.fn(),
    startQr: vi.fn(),
    pollQr: vi.fn(),
    login: vi.fn(),
    deleteAccount: vi.fn(),
    resolve: vi.fn(),
    listStreamers: vi.fn(),
    createStreamer: vi.fn(),
    updateStreamer: vi.fn(),
    deleteStreamer: vi.fn(),
    createTarget: vi.fn(),
    updateTarget: vi.fn(),
    deleteTarget: vi.fn(),
    inviteTarget: vi.fn(),
    getState: vi.fn(),
    getSettings: vi.fn(),
    updateSettings: vi.fn(),
  },
}));

const account: SteamAccountDto = {
  id: 1,
  steamId64: "76561198000000000",
  accountName: "pyro",
  createdAtUtc: "2026-01-01T00:00:00Z",
  lastLogonAtUtc: "2026-01-02T00:00:00Z",
  lastError: null,
  hasRefreshToken: true,
};

const target: SteamTargetDto = {
  id: 10,
  streamerId: 1,
  steamId64: "76561198000000001",
  discordUserId: "42",
  appIds: [730],
  isEnabled: true,
  messageTemplate: null,
  sendNonJoinableLobbies: true,
  lastAppId: null,
  lastLobbyId: null,
  lastDestination: null,
  updatedAtUtc: "2026-01-01T00:00:00Z",
};

const streamer: SteamStreamerDto = {
  id: 1,
  twitchLogin: "pyro",
  twitchId: "777",
  discordGuildId: null,
  discordChannelId: null,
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

const api = vi.mocked(steamApi);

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
    settings: null,
  });
};

describe("useSteamStore", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    resetStore();
    api.getAccount.mockResolvedValue(null);
    api.listStreamers.mockResolvedValue([]);
    api.getState.mockResolvedValue([]);
    api.getSettings.mockResolvedValue({ forwardLobbyInvites: true });
  });

  it("загружает аккаунт, стримеров и состояние целей", async () => {
    api.getAccount.mockResolvedValue(account);
    api.listStreamers.mockResolvedValue([streamer]);
    api.getState.mockResolvedValue([state]);

    await useSteamStore.getState().load();

    const store = useSteamStore.getState();

    expect(store.account).toEqual(account);
    expect(store.streamers).toEqual([streamer]);
    expect(store.targetStates[10]).toEqual(state);
    expect(store.isLoading).toBe(false);
    expect(store.error).toBeNull();
  });

  it("загружает настройки пересылки приглашений", async () => {
    api.getSettings.mockResolvedValue({ forwardLobbyInvites: false });

    await useSteamStore.getState().load();

    expect(useSteamStore.getState().settings).toEqual({
      forwardLobbyInvites: false,
    });
  });

  it("сбой загрузки настроек не ломает загрузку страницы", async () => {
    api.getSettings.mockRejectedValue(new Error("настройки недоступны"));
    api.getAccount.mockResolvedValue(account);

    await expect(useSteamStore.getState().load()).resolves.toBeUndefined();

    expect(useSteamStore.getState().settings).toBeNull();
    expect(useSteamStore.getState().account).toEqual(account);
    expect(useSteamStore.getState().isLoading).toBe(false);
  });

  it("сохраняет настройки и возвращает ответ сервиса", async () => {
    const updated = { forwardLobbyInvites: false };
    api.updateSettings.mockResolvedValue(updated);

    await expect(
      useSteamStore.getState().updateSettings({ forwardLobbyInvites: false })
    ).resolves.toEqual(updated);

    expect(api.updateSettings).toHaveBeenCalledWith({
      forwardLobbyInvites: false,
    });
    expect(useSteamStore.getState().settings).toEqual(updated);
  });

  it("закрывает пустые цели стримера пустым массивом", async () => {
    api.listStreamers.mockResolvedValue([
      { ...streamer, targets: undefined as unknown as SteamTargetDto[] },
    ]);

    await useSteamStore.getState().load();

    expect(useSteamStore.getState().streamers[0].targets).toEqual([]);
  });

  it("сохраняет текст ошибки загрузки и пробрасывает её", async () => {
    api.listStreamers.mockRejectedValue(new Error("сервис недоступен"));

    await expect(useSteamStore.getState().load()).rejects.toThrow(
      "сервис недоступен"
    );

    expect(useSteamStore.getState().isLoading).toBe(false);
    expect(useSteamStore.getState().error).toBe("сервис недоступен");
  });

  it("применяет снимок хаба, не теряя список стримеров", async () => {
    api.listStreamers.mockResolvedValue([streamer]);
    await useSteamStore.getState().load();

    useSteamStore.getState().applySnapshot({ account: null, targets: [state] });

    const store = useSteamStore.getState();

    expect(store.account).toBeNull();
    expect(store.targetStates[10]).toEqual(state);
    expect(store.streamers).toHaveLength(1);
  });

  it("заменяет и добавляет дельту состояния цели", () => {
    useSteamStore.getState().applyTargetState(state);
    useSteamStore
      .getState()
      .applyTargetState({ ...state, status: "не в лобби" });

    expect(useSteamStore.getState().targetStates[10].status).toBe("не в лобби");
    expect(Object.keys(useSteamStore.getState().targetStates)).toHaveLength(1);
  });

  it("применяет дельту аккаунта", () => {
    useSteamStore.getState().applyAccount(account);

    expect(useSteamStore.getState().account).toEqual(account);
  });

  it("начинает QR-вход и сохраняет ссылку", async () => {
    api.startQr.mockResolvedValue({ challengeUrl: "https://steam/qr" });

    await expect(useSteamStore.getState().startQr()).resolves.toBe(
      "https://steam/qr"
    );

    expect(useSteamStore.getState().qrChallengeUrl).toBe("https://steam/qr");
  });

  it("после успешного опроса QR обновляет аккаунт", async () => {
    api.pollQr.mockResolvedValue({
      status: "succeeded",
      steamId64: account.steamId64,
      accountName: account.accountName,
      message: null,
    });
    api.getAccount.mockResolvedValue(account);

    await useSteamStore.getState().pollQr();

    expect(useSteamStore.getState().account).toEqual(account);
    expect(useSteamStore.getState().qrStatus?.status).toBe("succeeded");
  });

  it("не запрашивает аккаунт, пока вход ждёт Guard", async () => {
    api.login.mockResolvedValue({
      status: "guard-required",
      steamId64: null,
      accountName: null,
      message: "device|",
    });

    const status = await useSteamStore.getState().login({
      login: "pyro",
      password: "secret",
    });

    expect(status.status).toBe("guard-required");
    expect(api.getAccount).not.toHaveBeenCalled();
  });

  it("отключает аккаунт и сбрасывает шаги входа", async () => {
    useSteamStore.setState({
      account,
      qrChallengeUrl: "https://steam/qr",
      qrStatus: {
        status: "pending",
        steamId64: null,
        accountName: null,
        message: null,
      },
    });
    api.deleteAccount.mockResolvedValue(undefined);

    await useSteamStore.getState().disconnect();

    expect(api.deleteAccount).toHaveBeenCalledOnce();
    expect(useSteamStore.getState().account).toBeNull();
    expect(useSteamStore.getState().qrChallengeUrl).toBeNull();
    expect(useSteamStore.getState().qrStatus).toBeNull();
  });

  it("добавляет, меняет и удаляет стримера", async () => {
    api.createStreamer.mockResolvedValue({
      ...streamer,
      id: 2,
      twitchLogin: "miku",
      targets: undefined as unknown as SteamTargetDto[],
    });
    await useSteamStore.getState().createStreamer({
      twitchLogin: "miku",
      isEnabled: true,
    });

    expect(useSteamStore.getState().streamers[0].targets).toEqual([]);

    api.updateStreamer.mockResolvedValue({
      ...streamer,
      id: 2,
      twitchLogin: "miku2",
      targets: [],
    });
    await useSteamStore
      .getState()
      .updateStreamer(2, { twitchLogin: "miku2", isEnabled: false });

    expect(useSteamStore.getState().streamers[0].twitchLogin).toBe("miku2");

    useSteamStore.setState({
      streamers: [{ ...streamer, targets: [target] }],
      targetStates: { 10: state },
    });
    api.deleteStreamer.mockResolvedValue(undefined);
    await useSteamStore.getState().deleteStreamer(1);

    expect(useSteamStore.getState().streamers).toEqual([]);
    expect(useSteamStore.getState().targetStates).toEqual({});
  });

  it("добавляет, меняет и удаляет цель", async () => {
    useSteamStore.setState({ streamers: [streamer] });

    const created = { ...target, id: 11 };
    api.createTarget.mockResolvedValue(created);
    await useSteamStore.getState().createTarget(1, {
      steamId64: target.steamId64,
      isEnabled: true,
      sendNonJoinableLobbies: true,
    });

    expect(
      useSteamStore.getState().streamers[0].targets.map(t => t.id)
    ).toEqual([10, 11]);

    api.updateTarget.mockResolvedValue({ ...target, isEnabled: false });
    await useSteamStore.getState().updateTarget(10, {
      steamId64: target.steamId64,
      isEnabled: false,
      sendNonJoinableLobbies: true,
    });

    expect(useSteamStore.getState().streamers[0].targets[0].isEnabled).toBe(
      false
    );

    useSteamStore.setState({ targetStates: { 10: state } });
    api.deleteTarget.mockResolvedValue(undefined);
    await useSteamStore.getState().deleteTarget(10);

    expect(
      useSteamStore.getState().streamers[0].targets.map(t => t.id)
    ).toEqual([11]);
    expect(useSteamStore.getState().targetStates).toEqual({});
  });

  it("передаёт Discord user id цели как есть", async () => {
    const discordUserId = "123456789012345678";
    api.createTarget.mockResolvedValue(target);

    await useSteamStore.getState().createTarget(1, {
      steamId64: target.steamId64,
      discordUserId,
      appIds: [730],
      isEnabled: true,
      sendNonJoinableLobbies: true,
    });

    expect(api.createTarget).toHaveBeenCalledWith(
      1,
      expect.objectContaining({ discordUserId })
    );
  });

  it("проксирует resolve", async () => {
    api.resolve.mockResolvedValue(target.steamId64);

    await expect(
      useSteamStore.getState().resolve("https://steamcommunity.com/id/pyro")
    ).resolves.toBe(target.steamId64);
  });

  it("отправляет приглашение в друзья", async () => {
    api.inviteTarget.mockResolvedValue("Запрос в друзья отправлен.");

    await expect(useSteamStore.getState().inviteTarget(10)).resolves.toBe(
      "Запрос в друзья отправлен."
    );
    expect(api.inviteTarget).toHaveBeenCalledWith(10);
  });

  it("перечитывает состояния целей после create/update/delete", async () => {
    useSteamStore.setState({ streamers: [streamer] });
    api.createTarget.mockResolvedValue({ ...target, id: 11 });
    api.getState.mockResolvedValueOnce([state]);

    await useSteamStore.getState().createTarget(1, {
      steamId64: target.steamId64,
      isEnabled: true,
      sendNonJoinableLobbies: true,
    });

    expect(api.getState).toHaveBeenCalledTimes(1);
    expect(useSteamStore.getState().targetStates).toEqual({ 10: state });

    const updatedState = { ...state, status: "не в друзьях" };
    api.updateTarget.mockResolvedValue({ ...target, isEnabled: false });
    api.getState.mockResolvedValueOnce([updatedState]);

    await useSteamStore.getState().updateTarget(10, {
      steamId64: target.steamId64,
      isEnabled: false,
      sendNonJoinableLobbies: true,
    });

    expect(api.getState).toHaveBeenCalledTimes(2);
    expect(useSteamStore.getState().targetStates).toEqual({ 10: updatedState });

    api.deleteTarget.mockResolvedValue(undefined);
    api.getState.mockResolvedValueOnce([]);

    await useSteamStore.getState().deleteTarget(10);

    expect(api.getState).toHaveBeenCalledTimes(3);
    expect(useSteamStore.getState().targetStates).toEqual({});
  });

  it("сохраняет мутацию, если перечитывание состояний упало", async () => {
    useSteamStore.setState({
      streamers: [streamer],
      targetStates: { 10: state },
    });
    const created = { ...target, id: 11 };
    api.createTarget.mockResolvedValue(created);
    api.getState.mockRejectedValue(new Error("хаб недоступен"));

    await expect(
      useSteamStore.getState().createTarget(1, {
        steamId64: target.steamId64,
        isEnabled: true,
        sendNonJoinableLobbies: true,
      })
    ).resolves.toEqual(created);

    expect(
      useSteamStore.getState().streamers[0].targets.map(t => t.id)
    ).toEqual([10, 11]);
    expect(useSteamStore.getState().targetStates).toEqual({ 10: state });

    api.updateTarget.mockResolvedValue({ ...target, isEnabled: false });
    await expect(
      useSteamStore.getState().updateTarget(10, {
        steamId64: target.steamId64,
        isEnabled: false,
        sendNonJoinableLobbies: true,
      })
    ).resolves.toEqual({ ...target, isEnabled: false });
    expect(useSteamStore.getState().streamers[0].targets[0].isEnabled).toBe(
      false
    );

    api.deleteTarget.mockResolvedValue(undefined);
    await expect(useSteamStore.getState().deleteTarget(11)).resolves.toBe(
      undefined
    );
    expect(
      useSteamStore.getState().streamers[0].targets.map(t => t.id)
    ).toEqual([10]);
  });
});
