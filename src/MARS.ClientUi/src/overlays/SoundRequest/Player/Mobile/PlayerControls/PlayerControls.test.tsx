import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import { usePlayerStore } from "../../stores/usePlayerStore";
import { PlayerControls } from "./PlayerControls";

describe("PlayerControls", () => {
  beforeEach(() => {
    usePlayerStore.setState({
      loading: false,
      playerState: { state: PlayerStateStateEnum.Paused } as never,
      actions: {
        handleTogglePlayPause: vi.fn(),
        handleStop: vi.fn(),
        handleSkip: vi.fn(),
      } as never,
    });
  });

  it("play/stop/skip зовут actions", () => {
    render(<PlayerControls />);
    fireEvent.click(screen.getByTitle("Воспроизвести"));
    expect(
      usePlayerStore.getState().actions?.handleTogglePlayPause
    ).toHaveBeenCalled();

    fireEvent.click(screen.getByTitle("Стоп"));
    expect(usePlayerStore.getState().actions?.handleStop).toHaveBeenCalled();

    fireEvent.click(screen.getByTitle("Пропустить трек"));
    expect(usePlayerStore.getState().actions?.handleSkip).toHaveBeenCalled();
  });

  it("при Playing кнопка показывает паузу", () => {
    usePlayerStore.setState({
      playerState: { state: PlayerStateStateEnum.Playing } as never,
    });
    render(<PlayerControls />);
    expect(screen.getByTitle("Пауза")).toBeTruthy();
  });

  it("без actions кнопки отключены", () => {
    usePlayerStore.setState({ actions: null });
    render(<PlayerControls />);
    expect(
      (screen.getByTitle("Воспроизвести") as HTMLButtonElement).disabled
    ).toBe(true);
    expect((screen.getByTitle("Стоп") as HTMLButtonElement).disabled).toBe(
      true
    );
  });
});
