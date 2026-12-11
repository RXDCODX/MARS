import "@testing-library/jest-dom/vitest";

import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import {
  queueFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerHud } from "./SoundRequestPlayerHud";

describe("SoundRequestPlayerHud", () => {
  beforeEach(() => {
    seedPlayerStore();
  });

  it("показывает цель и прогресс", () => {
    renderWithProviders(<SoundRequestPlayerHud />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Nightcall" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("progressbar", { name: "Прогресс трека" })
    ).toHaveAttribute("aria-valuetext", "1:42 из 4:18");
  });

  it("показывает поток запросов", () => {
    renderWithProviders(<SoundRequestPlayerHud />);

    expect(screen.getAllByTestId(/^hud-row-/)).toHaveLength(
      queueFixture.length
    );
  });

  it("переключает воспроизведение через actions стора", () => {
    renderWithProviders(<SoundRequestPlayerHud />);

    fireEvent.click(screen.getByRole("button", { name: "Пауза" }));

    expect(
      screen.getByRole("button", { name: "Воспроизвести" })
    ).toBeInTheDocument();
  });

  it("показывает пустой поток", () => {
    seedEmptyPlayerStore();
    renderWithProviders(<SoundRequestPlayerHud />);

    expect(
      screen.getByRole("heading", { level: 1, name: "НЕТ СИГНАЛА" })
    ).toBeInTheDocument();
    expect(
      screen.getByText(/ПОТОК ПУСТ \/\/ заказы не поступали/)
    ).toBeInTheDocument();
  });
});
