import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type { WaifuDto } from "@/shared/api/types/data-contracts";

const store = vi.hoisted(() => ({
  waifus: [] as WaifuDto[],
  husbands: [] as unknown[],
  isLoading: false,
  searchQuery: "",
  sortDirection: "desc" as "asc" | "desc",
  setSearchQuery: vi.fn(),
  toggleSortDirection: vi.fn(),
  startEditWaifu: vi.fn(),
  confirmDelete: vi.fn(),
  switchToHusbandAndEdit: vi.fn(),
}));

vi.mock("../store/useWaifuRollStore", () => ({
  useWaifuRollStore: (selector: (state: typeof store) => unknown) =>
    selector(store),
}));

import WaifuList from "./WaifuList";

const makeWaifu = (overrides: Partial<WaifuDto> = {}): WaifuDto => ({
  shikiId: "10499",
  name: "Аква",
  age: 0,
  whenAdded: "2026-01-01T00:00:00Z",
  lastOrder: "2026-01-01T00:00:00Z",
  orderCount: 1,
  isPrivated: false,
  imageUrl:
    "https://shikimori.io/system/characters/original/10499.jpg?1712610855",
  ...overrides,
});

describe("WaifuList", () => {
  beforeEach(() => {
    store.waifus = [];
    store.husbands = [];
  });

  it("renders the waifu image by the absolute URL from the store", () => {
    const waifu = makeWaifu();
    store.waifus = [waifu];

    render(<WaifuList />);

    const image = screen.getByRole("img", { name: waifu.name });

    expect(image).toHaveAttribute("src", waifu.imageUrl);
    expect(image).toHaveAttribute("loading", "lazy");
  });

  it("shows a placeholder instead of an empty card when the image fails", () => {
    store.waifus = [makeWaifu()];

    render(<WaifuList />);

    fireEvent.error(screen.getByRole("img", { name: "Аква" }));

    expect(screen.queryByRole("img", { name: "Аква" })).not.toBeInTheDocument();
    expect(
      screen.getByTestId("card-waifu-image-10499-placeholder")
    ).toBeInTheDocument();
  });

  it("shows the same placeholder when the card has no image URL", () => {
    store.waifus = [makeWaifu({ imageUrl: "" })];

    const { container } = render(<WaifuList />);

    expect(container.querySelector("img")).toBeNull();
    expect(
      screen.getByTestId("card-waifu-image-10499-placeholder")
    ).toBeInTheDocument();
  });
});
