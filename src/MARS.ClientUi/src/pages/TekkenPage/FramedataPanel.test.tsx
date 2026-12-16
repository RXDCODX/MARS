import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import FramedataPanel from "./FramedataPanel";
import { Providers } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  getCharacters: vi.fn(),
  getCharacter: vi.fn(),
  search: vi.fn(),
  addAlias: vi.fn(),
  removeAlias: vi.fn(),
}));

vi.mock("@/shared/api/framedata", () => ({
  framedataApi: mocks,
}));

const move = {
  command: "2+3",
  name: "Heat Burst",
  hitLevel: "m",
  damage: "12",
  startUpFrame: "i16",
  blockFrame: "+1",
  hitFrame: "+2c",
  counterHitFrame: null,
  recovery: "r30",
  videoUrl: "https://okizeme.gg/database/devil-jin#2%2B3",
  notes: ["heat burst"],
  stanceCode: "MCR",
  stanceName: "Mourning Crow",
  heatEngage: false,
  heatSmash: false,
  powerCrush: true,
  throw: false,
  homing: false,
  tornado: false,
  heatBurst: true,
  requiresHeat: false,
};

describe("FramedataPanel", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.getCharacters.mockResolvedValue([
      {
        slug: "devil-jin",
        name: "Devil Jin",
        aliases: ["dj"],
        moveCount: 1,
        hasImage: false,
        imageUrl: "/api/Framedata/characters/devil-jin/image",
      },
    ]);
    mocks.getCharacter.mockResolvedValue({
      slug: "devil-jin",
      name: "Devil Jin",
      aliases: ["dj"],
      hasImage: false,
      imageUrl: "/api/Framedata/characters/devil-jin/image",
      moves: [move],
    });
    mocks.addAlias.mockResolvedValue(["dj", "devil"]);
    mocks.removeAlias.mockResolvedValue(["devil"]);
    mocks.search.mockResolvedValue({
      query: "dvj 2+3",
      characterSlug: "devil-jin",
      characterName: "Devil Jin",
      total: 1,
      limit: 100,
      offset: 0,
      items: [{ characterSlug: "devil-jin", characterName: "Devil Jin", move }],
    });
  });

  it("загружает персонажа, показывает удары и редактирует алиасы", async () => {
    render(
      <Providers>
        <FramedataPanel />
      </Providers>
    );

    expect((await screen.findAllByText("Devil Jin")).length).toBeGreaterThan(0);
    expect((await screen.findAllByText("Heat Burst")).length).toBeGreaterThan(
      0
    );
    expect(screen.getByText("2+3")).toBeInTheDocument();
    expect(screen.getAllByText("Power Crush").length).toBeGreaterThan(0);

    fireEvent.change(screen.getByLabelText("Новый алиас персонажа"), {
      target: { value: "devil" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Добавить" }));

    await waitFor(() => {
      expect(mocks.addAlias).toHaveBeenCalledWith("devil-jin", "devil");
    });
    expect(await screen.findByText("devil")).toBeInTheDocument();
  });

  it("выполняет глобальный поиск по всем ударам и открывает результат", async () => {
    render(
      <Providers>
        <FramedataPanel />
      </Providers>
    );
    await screen.findAllByText("Devil Jin");

    fireEvent.change(screen.getByLabelText("Глобальный поиск по фреймдате"), {
      target: { value: "dvj 2+3" },
    });

    expect(await screen.findByText("Результаты поиска")).toBeInTheDocument();
    await waitFor(() => {
      expect(mocks.search).toHaveBeenCalledWith("dvj 2+3", { limit: 100 });
    });
    expect(await screen.findByText(/Найдено: 1/)).toBeInTheDocument();
    expect((await screen.findAllByText("Heat Burst")).length).toBeGreaterThan(
      0
    );
  });
});
