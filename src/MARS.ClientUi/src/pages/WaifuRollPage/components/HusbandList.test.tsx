import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type {
  HusbandDto,
  TwitchUserDto,
} from "@/shared/api/types/data-contracts";

const store = vi.hoisted(() => ({
  husbands: [] as HusbandDto[],
  waifus: [] as unknown[],
  twitchUsers: {} as Record<string, TwitchUserDto>,
  isLoading: false,
  searchQuery: "",
  sortDirection: "desc" as "asc" | "desc",
  setSearchQuery: vi.fn(),
  toggleSortDirection: vi.fn(),
  startEditHusband: vi.fn(),
  confirmDelete: vi.fn(),
  confirmUnmerge: vi.fn(),
}));

vi.mock("../store/useWaifuRollStore", () => ({
  useWaifuRollStore: (selector: (state: typeof store) => unknown) =>
    selector(store),
}));

import HusbandList from "./HusbandList";

const makeHusband = (overrides: Partial<HusbandDto> = {}): HusbandDto => ({
  twitchId: "123456789",
  whenOrdered: "2026-01-01T00:00:00Z",
  isPrivated: false,
  orderCount: 3,
  ...overrides,
});

const makeTwitchUser = (
  overrides: Partial<TwitchUserDto> = {}
): TwitchUserDto => ({
  twitchId: "123456789",
  userLogin: "pyro",
  displayName: "Pyro",
  profileImageUrl: "https://static-cdn.jtvnw.net/jtv_user_pictures/pyro.png",
  isModerator: false,
  isVip: false,
  isBroadcaster: false,
  isSimpleUser: false,
  isInBlockList: false,
  lastUpdated: "2026-01-01T00:00:00Z",
  createdAt: "2026-01-01T00:00:00Z",
  ...overrides,
});

describe("HusbandList", () => {
  beforeEach(() => {
    store.husbands = [];
    store.waifus = [];
    store.twitchUsers = {};
  });

  it("renders the Twitch avatar and display name for a known husband", () => {
    store.husbands = [makeHusband()];
    store.twitchUsers = {
      "123456789": makeTwitchUser(),
    };

    render(<HusbandList />);

    const image = screen.getByRole("img", { name: "Pyro" });

    expect(image).toHaveAttribute(
      "src",
      "https://static-cdn.jtvnw.net/jtv_user_pictures/pyro.png"
    );
    expect(image).toHaveAttribute("loading", "lazy");
    expect(screen.getByText("Pyro")).toBeInTheDocument();
    expect(screen.queryByText("123456789")).not.toBeInTheDocument();
  });

  it("falls back to a placeholder and the twitchId when no profile is known", () => {
    store.husbands = [makeHusband()];

    const { container } = render(<HusbandList />);

    expect(container.querySelector("img")).toBeNull();
    expect(
      screen.getByTestId("card-husband-image-123456789-placeholder")
    ).toBeInTheDocument();
    expect(screen.getByText("123456789")).toBeInTheDocument();
  });

  it("falls back to a placeholder when the known user has no avatar", () => {
    store.husbands = [makeHusband()];
    store.twitchUsers = {
      "123456789": makeTwitchUser({ profileImageUrl: undefined }),
    };

    const { container } = render(<HusbandList />);

    expect(container.querySelector("img")).toBeNull();
    expect(
      screen.getByTestId("card-husband-image-123456789-placeholder")
    ).toBeInTheDocument();
    expect(screen.getByText("Pyro")).toBeInTheDocument();
  });

  it("поиск, сортировка и кнопки действий зовут стор", () => {
    const husband = makeHusband({ isPrivated: true });
    store.husbands = [husband];
    render(<HusbandList />);

    fireEvent.change(
      screen.getByTestId("input-search").querySelector("input")!,
      {
        target: { value: "py" },
      }
    );
    expect(store.setSearchQuery).toHaveBeenCalledWith("py");

    fireEvent.click(screen.getByTestId("button-sort"));
    expect(store.toggleSortDirection).toHaveBeenCalled();

    fireEvent.click(screen.getByTestId("button-edit-123456789"));
    expect(store.startEditHusband).toHaveBeenCalledWith(husband);

    fireEvent.click(screen.getByTestId("button-unmerge-123456789"));
    expect(store.confirmUnmerge).toHaveBeenCalledWith("123456789");

    fireEvent.click(screen.getByTestId("button-delete-123456789"));
    expect(store.confirmDelete).toHaveBeenCalledWith("123456789");
  });

  it("без мужа в браке кнопки развода нет", () => {
    store.husbands = [makeHusband()];
    render(<HusbandList />);
    expect(screen.queryByTestId("button-unmerge-123456789")).toBeNull();
  });

  it("пустой список показывает empty-state", () => {
    store.husbands = [];
    render(<HusbandList />);
    expect(screen.getByTestId("empty-state")).toBeTruthy();
  });

  it("loading показывает спиннер", () => {
    store.isLoading = true;
    render(<HusbandList />);
    expect(screen.getByTestId("loading-spinner")).toBeTruthy();
  });
});
