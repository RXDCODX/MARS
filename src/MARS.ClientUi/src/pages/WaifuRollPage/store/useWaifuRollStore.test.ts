import { beforeEach, describe, expect, it, vi } from "vitest";

import type { TwitchUserDto } from "@/shared/api/types/data-contracts";

// Справочник Twitch-профилей: один запрос на страницу, поэтому двойной вызов
// (StrictMode, повторный рендер) не должен порождать второй HTTP-запрос.
const { twitchUsersListMock } = vi.hoisted(() => ({
  twitchUsersListMock: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: class {
    twitchUsersList = twitchUsersListMock;
  },
}));

import { useWaifuRollStore } from "./useWaifuRollStore";

const user = (overrides: Partial<TwitchUserDto> = {}): TwitchUserDto => ({
  twitchId: "42",
  userLogin: "pyro",
  displayName: "Pyro",
  isModerator: false,
  isVip: false,
  isBroadcaster: false,
  isInBlockList: false,
  lastUpdated: "2000-01-01T00:00:00Z",
  createdAt: "2000-01-01T00:00:00Z",
  ...overrides,
});

const okResponse = (users: TwitchUserDto[]) => ({
  data: { success: true, data: users },
});

describe("useWaifuRollStore — loadTwitchUsers", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    useWaifuRollStore.setState({
      twitchUsers: {},
      twitchUsersLoaded: false,
      isTwitchUsersLoading: false,
      error: "",
    });
  });

  it("делает один HTTP-запрос на два одновременных вызова", async () => {
    const pending = Promise.withResolvers<unknown>();
    twitchUsersListMock.mockReturnValueOnce(pending.promise);

    const first = useWaifuRollStore.getState().loadTwitchUsers();
    const second = useWaifuRollStore.getState().loadTwitchUsers();

    expect(twitchUsersListMock).toHaveBeenCalledTimes(1);

    pending.resolve(okResponse([user()]));
    await Promise.all([first, second]);

    expect(useWaifuRollStore.getState().twitchUsers["42"]).toEqual(user());
  });

  it("кэширует справочник по twitchId и не запрашивает его повторно", async () => {
    twitchUsersListMock.mockResolvedValue(okResponse([user()]));

    await useWaifuRollStore.getState().loadTwitchUsers();
    await useWaifuRollStore.getState().loadTwitchUsers();

    expect(twitchUsersListMock).toHaveBeenCalledTimes(1);
    expect(useWaifuRollStore.getState().twitchUsers["42"]).toEqual(user());
    expect(useWaifuRollStore.getState().twitchUsersLoaded).toBe(true);
  });

  it("не падает при ошибке сети и оставляет аватары-заглушки", async () => {
    twitchUsersListMock.mockRejectedValue(new Error("сеть недоступна"));

    await expect(
      useWaifuRollStore.getState().loadTwitchUsers()
    ).resolves.toBeUndefined();

    const state = useWaifuRollStore.getState();
    expect(state.isTwitchUsersLoading).toBe(false);
    expect(state.twitchUsers).toEqual({});
    expect(state.twitchUsersLoaded).toBe(false);
  });
});
