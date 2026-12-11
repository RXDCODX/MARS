import "@testing-library/jest-dom/vitest";

import { fireEvent, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import {
  queueFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerRail } from "./SoundRequestPlayerRail";

describe("SoundRequestPlayerRail", () => {
  beforeEach(() => {
    seedPlayerStore();
  });

  it("показывает текущий трек и прогресс из стора", () => {
    renderWithProviders(<SoundRequestPlayerRail />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Nightcall" })
    ).toBeInTheDocument();

    const progress = screen.getByRole("progressbar", {
      name: "Прогресс трека",
    });

    expect(progress).toHaveAttribute("aria-valuetext", "1:42 из 4:18");
  });

  it("переключает воспроизведение через actions стора", () => {
    renderWithProviders(<SoundRequestPlayerRail />);

    const playButton = screen.getByRole("button", { name: "Пауза" });

    fireEvent.click(playButton);

    expect(
      screen.getByRole("button", { name: "Воспроизвести" })
    ).toBeInTheDocument();
  });

  it("показывает очередь и переключается на историю", () => {
    renderWithProviders(<SoundRequestPlayerRail />);

    expect(screen.getAllByTestId(/^rail-row-/)).toHaveLength(
      queueFixture.length
    );

    fireEvent.click(screen.getByRole("button", { name: /История/ }));

    const table = screen.getByRole("table");
    const historyRows = within(table).getAllByRole("row");

    // Первая строка — заголовок таблицы.
    expect(historyRows).toHaveLength(5);
  });

  it("показывает пустое состояние без заказов", () => {
    seedEmptyPlayerStore();
    renderWithProviders(<SoundRequestPlayerRail />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Очередь пуста" })
    ).toBeInTheDocument();
    expect(
      screen.getAllByRole("button", { name: /Добавить трек/ }).length
    ).toBeGreaterThan(0);
    expect(
      screen.getByRole("button", { name: "Воспроизвести" })
    ).toBeInTheDocument();
  });
});
