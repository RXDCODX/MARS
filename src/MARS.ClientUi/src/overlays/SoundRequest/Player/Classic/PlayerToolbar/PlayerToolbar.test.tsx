import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { usePlayerStore } from "../../stores/usePlayerStore";
import { PlayerToolbar } from "./PlayerToolbar";

const mocks = vi.hoisted(() => ({
  showToast: vi.fn(),
  detail: vi.fn(),
  create: vi.fn(),
  spotifyStatus: vi.fn(),
}));

vi.mock("@/shared/utils/ToastModal", () => ({
  useToastModal: () => ({ showToast: mocks.showToast }),
}));

vi.mock("@/shared/api/http-clients/RootState", () => ({
  RootState: vi.fn(function () {
    return {
      rootStateDetail: mocks.detail,
      rootStateCreate: mocks.create,
    };
  }),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class SpotifyAuthStub {
    spotifyAuthStatusList = mocks.spotifyStatus;
  }
  return { ...actual, SpotifyAuth: SpotifyAuthStub };
});

const ok = (data: unknown) => ({ data: { success: true, data } });

describe("PlayerToolbar", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.detail.mockResolvedValue(ok({ value: "YouTube" }));
    mocks.create.mockResolvedValue(ok(null));
    mocks.spotifyStatus.mockResolvedValue(ok({ isLinked: true }));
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

  it("рендерит контролы и по клику переключает провайдера на Spotify", async () => {
    renderWithProviders(<PlayerToolbar />);

    expect(screen.getByTestId("player-toolbar")).toBeTruthy();
    expect(screen.getByTestId("button-play-pause")).toBeTruthy();
    expect(screen.getByTestId("button-skip")).toBeTruthy();

    const providerButton = await screen.findByTestId("button-provider-toggle");
    await waitFor(() =>
      expect((providerButton as HTMLButtonElement).disabled).toBe(false)
    );

    fireEvent.click(providerButton);

    await waitFor(() =>
      expect(mocks.create).toHaveBeenCalledWith(
        expect.objectContaining({ value: "Spotify" })
      )
    );
    await waitFor(() =>
      expect(mocks.showToast).toHaveBeenCalledWith(
        expect.objectContaining({ success: true })
      )
    );
  });
});
