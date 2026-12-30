import { beforeEach, describe, expect, it, vi } from "vitest";

import type { TwitchUserDto } from "@/shared/api/types/data-contracts";

import {
  useTwitchUsersStore,
  selectProcessedUsers,
} from "./useTwitchUsersStore";

const listMock = vi.fn();
const deleteMock = vi.fn();

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: vi.fn(function () {
    return {
      twitchUsersList: listMock,
      twitchUsersDelete: deleteMock,
    };
  }),
}));

const makeDto = (overrides: Partial<TwitchUserDto> = {}): TwitchUserDto => ({
  twitchId: "1",
  userLogin: "login",
  displayName: "Name",
  isModerator: false,
  isVip: false,
  isBroadcaster: false,
  isSimpleUser: false,
  isInBlockList: false,
  lastUpdated: "2020-01-01T00:00:00Z",
  createdAt: "2020-01-01T00:00:00Z",
  ...overrides,
});

describe("useTwitchUsersStore", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useTwitchUsersStore.setState({
      users: [],
      searchQuery: "",
      sortField: "displayName",
      sortDirection: "asc",
      hideFollowers: false,
      isLoading: false,
      isDeleting: false,
      error: "",
      confirmDeleteId: null,
      confirmDeleteName: "",
    });
  });

  it("загружает пользователей", async () => {
    listMock.mockResolvedValue({
      data: { success: true, data: [makeDto()] },
    });

    const result = await useTwitchUsersStore.getState().loadUsers();

    expect(result).toBeNull();
    expect(useTwitchUsersStore.getState().users).toHaveLength(1);
    expect(useTwitchUsersStore.getState().isLoading).toBe(false);
    expect(useTwitchUsersStore.getState().error).toBe("");
  });

  it("сохраняет ошибку при неуспешном ответе", async () => {
    listMock.mockResolvedValue({
      data: { success: false, message: "нет доступа" },
    });

    const result = await useTwitchUsersStore.getState().loadUsers();

    expect(result?.success).toBe(false);
    expect(useTwitchUsersStore.getState().users).toEqual([]);
    expect(useTwitchUsersStore.getState().error).toBe("нет доступа");
    expect(useTwitchUsersStore.getState().isLoading).toBe(false);
  });

  it("сохраняет ошибку при исключении", async () => {
    listMock.mockRejectedValue(new Error("сеть"));

    const result = await useTwitchUsersStore.getState().loadUsers();

    expect(result?.success).toBe(false);
    expect(useTwitchUsersStore.getState().error).toBe("сеть");
    expect(useTwitchUsersStore.getState().isLoading).toBe(false);
  });

  it("управляет поиском, сортировкой и фильтрами", () => {
    const store = useTwitchUsersStore.getState();
    store.setSearchQuery("abc");
    store.setSortField("userLogin");
    store.toggleSortDirection();
    store.setHideFollowers(true);

    const state = useTwitchUsersStore.getState();
    expect(state.searchQuery).toBe("abc");
    expect(state.sortField).toBe("userLogin");
    expect(state.sortDirection).toBe("desc");
    expect(state.hideFollowers).toBe(true);
  });

  it("открывает и закрывает подтверждение удаления", () => {
    useTwitchUsersStore.getState().openDeleteConfirm("id-1", "Name");
    expect(useTwitchUsersStore.getState().confirmDeleteId).toBe("id-1");
    expect(useTwitchUsersStore.getState().confirmDeleteName).toBe("Name");

    useTwitchUsersStore.getState().closeDeleteConfirm();
    expect(useTwitchUsersStore.getState().confirmDeleteId).toBeNull();
    expect(useTwitchUsersStore.getState().confirmDeleteName).toBe("");
  });

  it("возвращает ошибку удаления без выбранного пользователя", async () => {
    const result = await useTwitchUsersStore.getState().deleteUser();

    expect(result?.success).toBe(false);
  });

  it("удаляет пользователя и перезагружает список", async () => {
    useTwitchUsersStore.setState({
      confirmDeleteId: "id-1",
      confirmDeleteName: "Name",
    });
    deleteMock.mockResolvedValue({ data: { success: true } });
    listMock.mockResolvedValue({ data: { success: true, data: [] } });

    const result = await useTwitchUsersStore.getState().deleteUser();

    expect(deleteMock).toHaveBeenCalledWith("id-1");
    expect(result?.success).toBe(true);
    expect(useTwitchUsersStore.getState().confirmDeleteId).toBeNull();
    expect(useTwitchUsersStore.getState().isDeleting).toBe(false);
  });

  it("сохраняет ошибку удаления", async () => {
    useTwitchUsersStore.setState({ confirmDeleteId: "id-1" });
    deleteMock.mockRejectedValue(new Error("ошибка удаления"));

    const result = await useTwitchUsersStore.getState().deleteUser();

    expect(result?.success).toBe(false);
    expect(useTwitchUsersStore.getState().error).toBe("ошибка удаления");
    expect(useTwitchUsersStore.getState().isDeleting).toBe(false);
  });

  it("фильтрует и сортирует пользователей", () => {
    useTwitchUsersStore.setState({
      users: [
        {
          twitchId: "1",
          userLogin: "aaa",
          displayName: "Alice",
          isModerator: true,
          isVip: false,
          isBroadcaster: false,
          isInBlockList: false,
        } as any,
        {
          twitchId: "2",
          userLogin: "bbb",
          displayName: "Bob",
          isModerator: false,
          isVip: false,
          isBroadcaster: false,
          isInBlockList: false,
        } as any,
      ],
      searchQuery: "ali",
      sortField: "displayName",
      sortDirection: "asc",
      hideFollowers: false,
    });

    const processed = selectProcessedUsers(useTwitchUsersStore.getState());
    expect(processed).toHaveLength(1);
    expect(processed[0].displayName).toBe("Alice");
  });

  it("hideFollowers оставляет только роли выше фолловера", () => {
    const mk = (overrides: Record<string, unknown>) =>
      ({
        twitchId: "1",
        userLogin: "u",
        displayName: "U",
        isModerator: false,
        isVip: false,
        isBroadcaster: false,
        isInBlockList: false,
        ...overrides,
      }) as never;
    useTwitchUsersStore.setState({
      users: [
        mk({ twitchId: "plain" }),
        mk({ twitchId: "mod", isModerator: true }),
        mk({ twitchId: "vip", isVip: true }),
        mk({ twitchId: "blocked", isInBlockList: true }),
        mk({ twitchId: "caster", isBroadcaster: true }),
      ],
      searchQuery: "",
      sortField: "displayName",
      sortDirection: "asc",
      hideFollowers: true,
    });

    const processed = selectProcessedUsers(useTwitchUsersStore.getState());
    expect(processed.map(u => u.twitchId)).not.toContain("plain");
    expect(processed.map(u => u.twitchId)).toContain("mod");
    expect(processed.map(u => u.twitchId)).toContain("blocked");
  });

  it("сортировка по роли: broadcaster выше mod выше vip выше blocklist выше прочих", () => {
    const mk = (id: string, overrides: Record<string, unknown>) =>
      ({
        twitchId: id,
        userLogin: id,
        displayName: id,
        isModerator: false,
        isVip: false,
        isBroadcaster: false,
        isInBlockList: false,
        ...overrides,
      }) as never;
    useTwitchUsersStore.setState({
      users: [
        mk("plain", {}),
        mk("blocked", { isInBlockList: true }),
        mk("caster", { isBroadcaster: true }),
        mk("vip", { isVip: true }),
        mk("mod", { isModerator: true }),
      ],
      searchQuery: "",
      sortField: "role",
      sortDirection: "asc",
      hideFollowers: false,
    });

    const processed = selectProcessedUsers(useTwitchUsersStore.getState());
    expect(processed[0].twitchId).toBe("caster");
    expect(processed[1].twitchId).toBe("mod");
    expect(processed[2].twitchId).toBe("vip");

    useTwitchUsersStore.setState({ sortDirection: "desc" });
    const reversed = selectProcessedUsers(useTwitchUsersStore.getState());
    expect(reversed[0].twitchId).toBe("plain");
  });

  it("поиск по userLogin и twitchId, сортировка по userLogin desc", () => {
    useTwitchUsersStore.setState({
      users: [
        {
          twitchId: "777",
          userLogin: "zelda",
          displayName: "Zelda",
          isModerator: false,
          isVip: false,
          isBroadcaster: false,
          isInBlockList: false,
        } as never,
        {
          twitchId: "888",
          userLogin: "alpha",
          displayName: "Alpha",
          isModerator: false,
          isVip: false,
          isBroadcaster: false,
          isInBlockList: false,
        } as never,
      ],
      searchQuery: "777",
      sortField: "userLogin",
      sortDirection: "desc",
      hideFollowers: false,
    });

    expect(
      selectProcessedUsers(useTwitchUsersStore.getState()).map(u => u.userLogin)
    ).toEqual(["zelda"]);

    useTwitchUsersStore.setState({ searchQuery: "ALP" });
    expect(
      selectProcessedUsers(useTwitchUsersStore.getState()).map(u => u.userLogin)
    ).toEqual(["alpha"]);
  });
});
