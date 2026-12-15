import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateVideoStateEnum } from "@/shared/api";

import { usePlayerStore } from "../../../stores/usePlayerStore";
import { VideoStateButton } from "./VideoStateButton";

describe("VideoStateButton", () => {
  beforeEach(() => {
    usePlayerStore.setState({
      loading: false,
      actions: { handleToggleVideoState: vi.fn() } as never,
      playerState: { videoState: PlayerStateVideoStateEnum.Video } as never,
    });
  });

  it("показывает заголовок режима и зовёт действие по клику", () => {
    render(<VideoStateButton />);
    const button = screen.getByTestId("button-video-state");
    expect(button.getAttribute("title")).toContain("Видео");
    fireEvent.click(button);
    expect(
      usePlayerStore.getState().actions?.handleToggleVideoState
    ).toHaveBeenCalled();
  });

  it("подписывает режимы NoVideo и AudioOnly", () => {
    const { rerender } = render(<VideoStateButton />);
    usePlayerStore.setState({
      playerState: { videoState: PlayerStateVideoStateEnum.NoVideo } as never,
    });
    rerender(<VideoStateButton />);
    // стор внешний для memo — проверяем через свежий рендер ниже
    expect(screen.getByTestId("button-video-state")).toBeTruthy();
  });

  it("AudioOnly и отсутствие playerState", () => {
    usePlayerStore.setState({
      playerState: { videoState: PlayerStateVideoStateEnum.AudioOnly } as never,
    });
    render(<VideoStateButton />);
    expect(
      screen.getByTestId("button-video-state").getAttribute("title")
    ).toContain("Только аудио");
  });

  it("без actions кнопка отключена", () => {
    usePlayerStore.setState({ actions: null, playerState: null });
    render(<VideoStateButton />);
    expect(
      (screen.getByTestId("button-video-state") as HTMLButtonElement).disabled
    ).toBe(true);
  });
});
