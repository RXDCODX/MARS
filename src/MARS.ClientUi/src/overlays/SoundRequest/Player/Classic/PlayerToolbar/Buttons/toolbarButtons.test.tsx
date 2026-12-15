import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import { usePlayerStore } from "../../../stores/usePlayerStore";
import { VolumeSlider } from "../../VolumeSlider/VolumeSlider";
import { MuteButton } from "./MuteButton";
import { PlayPauseButton } from "./PlayPauseButton";
import { PreviousButton } from "./PreviousButton";
import { SkipButton } from "./SkipButton";
import { StopButton } from "./StopButton";

const actions = {
  handleMute: vi.fn(),
  handleTogglePlayPause: vi.fn(),
  handlePlayPrevious: vi.fn(),
  handleSkip: vi.fn(),
  handleStop: vi.fn(),
  handleVolumeChange: vi.fn(),
  handleToggleVideoState: vi.fn(),
  handleSetVideoState: vi.fn(),
};

function sliderRoot(container: HTMLElement): HTMLDivElement {
  const root = [...container.querySelectorAll<HTMLDivElement>("div")].find(
    element =>
      element.style.cursor === "pointer" ||
      element.style.cursor === "not-allowed"
  );
  if (!root) throw new Error("slider root not found");
  root.getBoundingClientRect = () =>
    ({
      left: 100,
      right: 300,
      width: 200,
      height: 20,
      top: 0,
      bottom: 20,
      x: 100,
      y: 0,
      toJSON: () => {},
    }) as DOMRect;
  root.setPointerCapture = vi.fn();
  return root;
}

describe("кнопки тулбара Classic", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    usePlayerStore.setState({
      loading: false,
      volume: 40,
      actions: actions as never,
      playerState: {
        state: PlayerStateStateEnum.Paused,
        isMuted: false,
      } as never,
    });
  });

  it("MuteButton: звук вкл -> handleMute, после мьюта заголовок меняется", () => {
    render(<MuteButton />);
    const button = screen.getByTestId("button-mute");
    expect(button.getAttribute("title")).toBe("Звук вкл.");
    fireEvent.click(button);
    expect(actions.handleMute).toHaveBeenCalledTimes(1);

    act(() => {
      usePlayerStore.setState({
        playerState: { isMuted: true } as never,
      });
    });
    expect(screen.getByTestId("button-mute").getAttribute("title")).toBe(
      "Звук выкл."
    );
  });

  it("PlayPauseButton: пауза -> handleTogglePlayPause, в Playing заголовок «Пауза»", () => {
    render(<PlayPauseButton />);
    const button = screen.getByTestId("button-play-pause");
    expect(button.getAttribute("title")).toBe("Воспроизвести");
    fireEvent.click(button);
    expect(actions.handleTogglePlayPause).toHaveBeenCalledTimes(1);

    act(() => {
      usePlayerStore.setState({
        playerState: { state: PlayerStateStateEnum.Playing } as never,
      });
    });
    expect(screen.getByTestId("button-play-pause").getAttribute("title")).toBe(
      "Пауза"
    );
  });

  it("PreviousButton зовёт handlePlayPrevious", () => {
    render(<PreviousButton />);
    fireEvent.click(screen.getByTestId("button-previous"));
    expect(actions.handlePlayPrevious).toHaveBeenCalledTimes(1);
  });

  it("SkipButton зовёт handleSkip", () => {
    render(<SkipButton />);
    fireEvent.click(screen.getByTestId("button-skip"));
    expect(actions.handleSkip).toHaveBeenCalledTimes(1);
  });

  it("StopButton зовёт handleStop", () => {
    render(<StopButton />);
    fireEvent.click(screen.getByTestId("button-stop"));
    expect(actions.handleStop).toHaveBeenCalledTimes(1);
  });

  it("при loading кнопки отключены", () => {
    usePlayerStore.setState({ loading: true });
    render(<MuteButton />);
    expect(
      (screen.getByTestId("button-mute") as HTMLButtonElement).disabled
    ).toBe(true);
  });

  it("без actions кнопки отключены", () => {
    usePlayerStore.setState({ actions: null });
    render(<PlayPauseButton />);
    expect(
      (screen.getByTestId("button-play-pause") as HTMLButtonElement).disabled
    ).toBe(true);
    render(<SkipButton />);
    expect(
      (screen.getByTestId("button-skip") as HTMLButtonElement).disabled
    ).toBe(true);
  });

  it("VolumeSlider: движение ползунка зовёт handleVolumeChange со значением", () => {
    const { container } = render(<VolumeSlider />);
    expect(screen.getByText("40%")).toBeTruthy();
    const root = sliderRoot(container);
    fireEvent.pointerMove(root, { clientX: 200, buttons: 1, pointerId: 1 });
    expect(actions.handleVolumeChange).toHaveBeenCalledWith(50);
  });
});
