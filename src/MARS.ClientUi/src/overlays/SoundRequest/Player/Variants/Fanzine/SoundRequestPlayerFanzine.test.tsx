import "@testing-library/jest-dom/vitest";

import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import {
  queueFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerFanzine } from "./SoundRequestPlayerFanzine";

describe("SoundRequestPlayerFanzine", () => {
  beforeEach(() => {
    seedPlayerStore();
  });

  it("показывает текущий трек и штамп состояния", () => {
    renderWithProviders(<SoundRequestPlayerFanzine />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Nightcall" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("progressbar", { name: "Прогресс трека" })
    ).toHaveAttribute("aria-valuetext", "1:42 из 4:18");
    expect(
      screen.getByLabelText("Состояние пульта: ИГРАЕТ")
    ).toBeInTheDocument();
  });

  it("показывает очередь и историю", () => {
    renderWithProviders(<SoundRequestPlayerFanzine />);

    expect(screen.getAllByTestId(/^fanzine-row-/)).toHaveLength(
      queueFixture.length
    );
    expect(
      screen.getByRole("heading", { level: 2, name: "Было" })
    ).toBeInTheDocument();
  });

  it("переключает воспроизведение через actions стора", () => {
    renderWithProviders(<SoundRequestPlayerFanzine />);

    fireEvent.click(screen.getByRole("button", { name: "Пауза" }));

    expect(
      screen.getByRole("button", { name: "Воспроизвести" })
    ).toBeInTheDocument();
    expect(
      screen.getByLabelText("Состояние пульта: ПАУЗА")
    ).toBeInTheDocument();
  });

  it("показывает пустые состояния", () => {
    seedEmptyPlayerStore();
    renderWithProviders(<SoundRequestPlayerFanzine />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Очередь пуста" })
    ).toBeInTheDocument();
    expect(
      screen.getByText(/Пусто\. Заказы зрителей появятся здесь списком\./)
    ).toBeInTheDocument();
  });
});
