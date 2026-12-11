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

import { SoundRequestPlayerTabbed } from "./SoundRequestPlayerTabbed";

describe("SoundRequestPlayerTabbed", () => {
  beforeEach(() => {
    seedPlayerStore();
  });

  it("открывается на вкладке «Сейчас» и показывает текущий трек", () => {
    renderWithProviders(<SoundRequestPlayerTabbed />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Nightcall" })
    ).toBeInTheDocument();
    expect(screen.getByRole("tab", { name: /Сейчас/ })).toHaveAttribute(
      "aria-selected",
      "true"
    );
    expect(
      screen.getByRole("progressbar", { name: "Прогресс трека" })
    ).toHaveAttribute("aria-valuetext", "1:42 из 4:18");
  });

  it("переключает экраны вкладками", () => {
    renderWithProviders(<SoundRequestPlayerTabbed />);

    fireEvent.click(screen.getByRole("tab", { name: /Очередь/ }));

    expect(screen.getAllByTestId(/^tabbed-row-/)).toHaveLength(
      queueFixture.length
    );

    fireEvent.click(screen.getByRole("tab", { name: /История/ }));

    expect(screen.getAllByTestId(/^tabbed-history-/)).toHaveLength(4);

    fireEvent.click(screen.getByRole("tab", { name: /Настройки/ }));

    expect(
      screen.getByRole("heading", { level: 2, name: "Настройки пульта" })
    ).toBeInTheDocument();
  });

  it("выбирает режим показа напрямую из настроек", () => {
    renderWithProviders(<SoundRequestPlayerTabbed />);

    fireEvent.click(screen.getByRole("tab", { name: /Настройки/ }));
    fireEvent.click(screen.getByRole("button", { name: "Только аудио" }));

    expect(
      screen.getByRole("button", { name: "Только аудио" })
    ).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByRole("button", { name: "Видео" })).toHaveAttribute(
      "aria-pressed",
      "false"
    );
    expect(usePlayerStore.getState().playerState?.videoState).toBe(
      PlayerStateVideoStateEnum.AudioOnly
    );
  });

  it("переключает воспроизведение через actions стора", () => {
    renderWithProviders(<SoundRequestPlayerTabbed />);

    fireEvent.click(screen.getAllByRole("button", { name: "Пауза" })[0]);

    expect(
      screen.getAllByRole("button", { name: "Воспроизвести" }).length
    ).toBeGreaterThan(0);
  });

  it("показывает пустое состояние очереди", () => {
    seedEmptyPlayerStore();
    renderWithProviders(<SoundRequestPlayerTabbed />);

    fireEvent.click(screen.getByRole("tab", { name: /Очередь/ }));

    expect(
      screen.getByText(/Очередь пуста — заказы зрителей появятся здесь/)
    ).toBeInTheDocument();
  });
});
