import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import TwitchUsersPage from "./TwitchUsersPage";

const store = vi.hoisted(
  () =>
    ({
      users: [] as unknown[],
      searchQuery: "",
      sortField: "displayName",
      sortDirection: "asc",
      hideFollowers: false,
      isLoading: false,
      isDeleting: false,
      error: "",
      confirmDeleteId: null,
      confirmDeleteName: "",
      loadUsers: vi.fn().mockResolvedValue(null),
      setSearchQuery: vi.fn(),
      setSortField: vi.fn(),
      toggleSortDirection: vi.fn(),
      setHideFollowers: vi.fn(),
      openDeleteConfirm: vi.fn(),
      closeDeleteConfirm: vi.fn(),
      deleteUser: vi.fn(),
    }) as Record<string, unknown>
);

vi.mock("./store/useTwitchUsersStore", () => ({
  useTwitchUsersStore: (selector: (state: unknown) => unknown) =>
    selector(store),
  selectProcessedUsers: (state: Record<string, unknown>) => state.users,
}));

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter>
        <TwitchUsersPage />
      </MemoryRouter>
    </Providers>
  );

const user = {
  twitchId: "42",
  userLogin: "pyro",
  displayName: "Pyro",
  profileImageUrl: null,
  chatColor: null,
  isModerator: false,
  isVip: false,
  isBroadcaster: true,
  isInBlockList: false,
  aliasNickname: null,
  followedAt: null,
  lastUpdated: "2026-12-06T00:00:00Z",
  createdAt: "2026-12-06T00:00:00Z",
};

describe("TwitchUsersPage", () => {
  beforeEach(() => {
    store.users = [];
    store.error = "";
    store.isLoading = false;
    store.loadUsers = vi.fn().mockResolvedValue(null);
  });

  it("renders the page heading and management toolbar", async () => {
    renderPage();

    expect(screen.getByText("Пользователи Twitch")).toBeTruthy();
    expect(
      screen.getByRole("toolbar", { name: "Панель управления пользователями" })
    ).toBeTruthy();
    await waitFor(() => {
      expect(store.loadUsers).toHaveBeenCalled();
    });
  });

  it("renders users from the store", async () => {
    store.users = [user];

    renderPage();

    await waitFor(() => {
      expect(screen.getByText("Pyro")).toBeTruthy();
    });
    expect(screen.getByText("@pyro")).toBeTruthy();
    expect(screen.getByText("Broadcaster")).toBeTruthy();
    expect(screen.getByTestId("button-edit-42")).toBeTruthy();
  });

  it("renders the empty-table text when there are no users", () => {
    renderPage();

    expect(
      screen.getByText("Пользователи Twitch пока не загружены")
    ).toBeTruthy();
  });

  it("renders the error state with a retry action", () => {
    store.error = "Сервер недоступен";

    renderPage();

    expect(screen.getByText("Ошибка загрузки пользователей")).toBeTruthy();
    expect(screen.getByText("Сервер недоступен")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Повторить загрузку" })
    ).toBeTruthy();
  });
});
