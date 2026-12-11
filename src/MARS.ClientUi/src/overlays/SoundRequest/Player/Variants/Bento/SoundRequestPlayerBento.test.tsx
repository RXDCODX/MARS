import "@testing-library/jest-dom/vitest";

import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { PlayerStateVideoStateEnum } from "@/shared/api";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { usePlayerStore } from "../../stores/usePlayerStore";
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

    // Сегмент выбирает режим напрямую: один клик по «Аудио» из «Видео»
    // должен дать именно аудио, а не следующий шаг цикла.
    fireEvent.click(screen.getByRole("button", { name: "Аудио" }));

    expect(screen.getByRole("button", { name: "Аудио" })).toHaveAttribute(
      "aria-pressed",
      "true"
    );
    expect(screen.getByRole("button", { name: "Видео" })).toHaveAttribute(
      "aria-pressed",
      "false"
    );
    expect(usePlayerStore.getState().playerState?.videoState).toBe(
      PlayerStateVideoStateEnum.AudioOnly
    );
  });
});
