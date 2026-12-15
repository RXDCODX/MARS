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
});
