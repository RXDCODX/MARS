import { act, fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { usePlayerStore } from "../../stores/usePlayerStore";
import { useAddTrackModalStore } from "./stores/useAddTrackModalStore";
import { PlayerToolbar } from "./PlayerToolbar";

describe("PlayerToolbar", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useAddTrackModalStore.setState({ isOpen: false });
    usePlayerStore.setState({
      loading: false,
      volume: 50,
      actions: {
        handleMute: vi.fn(),
        handleTogglePlayPause: vi.fn(),
        handlePlayPrevious: vi.fn(),
        handleSkip: vi.fn(),
        handleStop: vi.fn(),
        handleVolumeChange: vi.fn(),
        handleToggleVideoState: vi.fn(),
        handleSetVideoState: vi.fn(),
      } as never,
      playerState: {
        state: PlayerStateStateEnum.Paused,
        isMuted: false,
        currentQueueItem: {
          track: { id: "track-1", duration: "PT3M0S" },
        },
      } as never,
    });
  });

  it("рендерит контролы и открывает модалку добавления по кнопке YouTube", () => {
    renderWithProviders(<PlayerToolbar />);

    expect(screen.getByTestId("player-toolbar")).toBeTruthy();
    expect(screen.getByTestId("player-progress")).toBeTruthy();
    expect(screen.getByTestId("button-play-pause")).toBeTruthy();
    expect(screen.getByTestId("button-skip")).toBeTruthy();

    const youtubeButton = screen.getByTestId("button-youtube-add-track");
    expect(youtubeButton).toHaveTextContent("YouTube");

    fireEvent.click(youtubeButton);
    act(() => {
      expect(useAddTrackModalStore.getState().isOpen).toBe(true);
    });
  });

  it("не показывает отдельную кнопку плюса", () => {
    renderWithProviders(<PlayerToolbar />);
    expect(screen.queryByTestId("button-add-track")).toBeNull();
  });
});
