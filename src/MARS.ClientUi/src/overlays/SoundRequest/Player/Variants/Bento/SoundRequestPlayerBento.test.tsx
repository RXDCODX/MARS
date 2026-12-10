import "@testing-library/jest-dom/vitest";

import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import {
  queueFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerBento } from "./SoundRequestPlayerBento";

describe("SoundRequestPlayerBento", () => {
  beforeEach(() => {
    seedPlayerStore();
  });

  it("раскладывает трек, очередь и историю по плиткам", () => {
    renderWithProviders(<SoundRequestPlayerBento />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Nightcall" })
    ).toBeInTheDocument();
    expect(screen.getAllByTestId(/^bento-row-/)).toHaveLength(
      queueFixture.length
    );
    expect(
      screen.getByRole("progressbar", { name: "Прогресс трека" })
    ).toHaveAttribute("aria-valuetext", "1:42 из 4:18");
  });

  it("переключает воспроизведение через actions стора", () => {
    renderWithProviders(<SoundRequestPlayerBento />);

    fireEvent.click(screen.getByRole("button", { name: "Пауза" }));

    expect(
      screen.getByRole("button", { name: "Воспроизвести" })
    ).toBeInTheDocument();
  });

  it("показывает пустые состояния плиток", () => {
    seedEmptyPlayerStore();
    renderWithProviders(<SoundRequestPlayerBento />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Очередь пуста" })
    ).toBeInTheDocument();
    expect(screen.getByText("Очередь пуста.")).toBeInTheDocument();
    expect(screen.getByText("Пока ничего не играло.")).toBeInTheDocument();
  });

  it("переключает режим показа сегментами", () => {
    renderWithProviders(<SoundRequestPlayerBento />);

    // Режим переключается циклом: видео → без видео → только аудио.
    fireEvent.click(screen.getByRole("button", { name: "Аудио" }));
    fireEvent.click(screen.getByRole("button", { name: "Аудио" }));

    expect(screen.getByRole("button", { name: "Аудио" })).toHaveAttribute(
      "aria-pressed",
      "true"
    );
  });
});
