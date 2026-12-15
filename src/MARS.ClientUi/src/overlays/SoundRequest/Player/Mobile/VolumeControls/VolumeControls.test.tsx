import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateVideoStateEnum } from "@/shared/api";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { usePlayerStore } from "../../stores/usePlayerStore";
import { VolumeControls } from "./VolumeControls";

describe("VolumeControls", () => {
  beforeEach(() => {
    usePlayerStore.setState({
      volume: 40,
      loading: false,
      playerState: {
        isMuted: false,
        videoState: PlayerStateVideoStateEnum.Video,
      } as never,
      actions: {
        handleMute: vi.fn(),
        handleToggleVideoState: vi.fn(),
        handleVolumeChange: vi.fn(),
      } as never,
    });
  });

  it("рендерит громкость и вызывает actions", () => {
    renderWithProviders(<VolumeControls />);
    expect(screen.getByText("40%")).toBeTruthy();

    fireEvent.click(screen.getByLabelText("Звук вкл."));
    expect(usePlayerStore.getState().actions?.handleMute).toHaveBeenCalled();

    fireEvent.click(screen.getByLabelText("Переключить режим отображения"));
    expect(
      usePlayerStore.getState().actions?.handleToggleVideoState
    ).toHaveBeenCalled();

    fireEvent.change(screen.getByLabelText("Громкость"), {
      target: { value: "70" },
    });
    expect(
      usePlayerStore.getState().actions?.handleVolumeChange
    ).toHaveBeenCalledWith(70);
  });

  it("без actions кнопки отключены, muted-состояние меняет подпись", () => {
    usePlayerStore.setState({
      actions: null,
      playerState: {
        isMuted: true,
        videoState: PlayerStateVideoStateEnum.AudioOnly,
      } as never,
    });
    render(<VolumeControls />);
    expect(screen.getByLabelText("Звук выкл.")).toBeTruthy();
    expect(
      (screen.getByLabelText("Звук выкл.") as HTMLButtonElement).disabled
    ).toBe(true);
  });
});
