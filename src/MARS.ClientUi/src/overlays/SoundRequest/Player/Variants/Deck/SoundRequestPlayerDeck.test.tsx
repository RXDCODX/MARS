import "@testing-library/jest-dom/vitest";

import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import {
  queueFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerDeck } from "./SoundRequestPlayerDeck";

describe("SoundRequestPlayerDeck", () => {
  beforeEach(() => {
    seedPlayerStore();
  });

  it("показывает трек на деке A и следующий заказ на деке B", () => {
    renderWithProviders(<SoundRequestPlayerDeck />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Nightcall" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { level: 2, name: "Плачу на техно" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("progressbar", { name: "Прогресс трека" })
    ).toHaveAttribute("aria-valuetext", "1:42 из 4:18");
  });

  it("показывает весь список подсказок", () => {
    renderWithProviders(<SoundRequestPlayerDeck />);

    expect(screen.getAllByTestId(/^deck-row-/)).toHaveLength(
      queueFixture.length
    );
  });

  it("переключает воспроизведение через actions стора", () => {
    renderWithProviders(<SoundRequestPlayerDeck />);

    fireEvent.click(screen.getByRole("button", { name: "Пауза" }));

    expect(
      screen.getByRole("button", { name: "Воспроизвести" })
    ).toBeInTheDocument();
  });

  it("показывает пустые состояния без заказов", () => {
    seedEmptyPlayerStore();
    renderWithProviders(<SoundRequestPlayerDeck />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Нет трека" })
    ).toBeInTheDocument();
    expect(
      screen.getByText(/Очередь пуста — заказы появятся здесь/)
    ).toBeInTheDocument();
  });
});
