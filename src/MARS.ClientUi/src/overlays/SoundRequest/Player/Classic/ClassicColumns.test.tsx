/* eslint-disable unicorn/no-null, unicorn/no-global-object-property-assignment -- null в ассертах и полифилл CSS.escape для jsdom */
import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import {
  StreamerConsoleViewMode,
  usePlayerStore,
} from "../stores/usePlayerStore";
import { TrackColumn } from "./TrackColumn";
import { UserColumn } from "./UserColumn";

const mocks = vi.hoisted(() => ({
  showToast: vi.fn(),
  queueDelete: vi.fn(),
  playNowCreate: vi.fn(),
  queueReorderCreate: vi.fn(),
}));

vi.mock("@/shared/utils/ToastModal", () => ({
  useToastModal: () => ({ showToast: mocks.showToast }),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class SoundRequestStub {
    soundRequestQueueDelete = mocks.queueDelete;
    soundRequestPlayNowCreate = mocks.playNowCreate;
    soundRequestQueueReorderCreate = mocks.queueReorderCreate;
  }
  return { ...actual, SoundRequest: SoundRequestStub };
});

if (!(globalThis.CSS as { escape?: unknown } | undefined)?.escape) {
  (globalThis as { CSS?: unknown }).CSS = {
    escape: (value: string) => value,
  };
}

const makeTrack = (id: string, trackName: string) => ({
  id,
  trackName,
  authors: ["Author"],
  duration: "00:03:00",
  url: `https://example.test/${id}`,
  lastTimePlays: "2026-01-01T00:00:00.000Z",
  isDeleted: false,
  createdAt: "2026-01-01T00:00:00.000Z",
  updatedAt: "2026-01-01T00:00:00.000Z",
  title: trackName,
});

const makeItem = (id: string, trackId: string, trackName: string) => ({
  id,
  trackId,
  track: makeTrack(trackId, trackName),
  queueOrder: 1,
  requestedByTwitchId: `user-${trackId}`,
  requestedAt: "2026-01-01T00:00:00.000Z",
});

const currentItem = makeItem("qi-current", "track-current", "Current Song");
const queueItems = [
  makeItem("qi-2", "track-2", "Second Song"),
  makeItem("qi-3", "track-3", "Third Song"),
];
const historyItems = [
  makeItem("qi-h1", "track-h1", "History One"),
  makeItem("qi-h2", "track-h2", "History Two"),
];

function seed(viewMode: StreamerConsoleViewMode) {
  usePlayerStore.setState({
    playerState: {
      id: "state-1",
      stateVersion: "v1",
      state: PlayerStateStateEnum.Playing,
      videoState: "Video",
      isMuted: false,
      pausedByMute: false,
      volume: 50,
      currentQueueItem: currentItem,
    } as never,
    queue: [...queueItems],
    history: [...historyItems],
    viewMode,
  });
}

beforeEach(() => {
  vi.clearAllMocks();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "error").mockImplementation(() => {});
  const ok = { data: { success: true, message: "", data: [] } };
  mocks.queueDelete.mockResolvedValue(ok);
  mocks.playNowCreate.mockResolvedValue(ok);
  mocks.queueReorderCreate.mockResolvedValue(ok);
});

describe("TrackColumn", () => {
  it("renders current and queue tracks in default mode", () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    expect(screen.getByTestId("track-item-track-current")).toBeTruthy();
    expect(screen.getByText("Current Song")).toBeTruthy();
    expect(screen.getByText("Second Song")).toBeTruthy();
    expect(screen.getByText("Third Song")).toBeTruthy();
  });

  it("limits queue in with-history mode and forwards scroll", () => {
    seed(StreamerConsoleViewMode.WithHistory);
    const onScroll = vi.fn();
    const { container } = render(<TrackColumn onScroll={onScroll} />);
    expect(screen.getByText("Current Song")).toBeTruthy();
    expect(screen.getByText("Second Song")).toBeTruthy();

    const scrollList = container.firstElementChild?.firstElementChild;
    expect(scrollList).toBeTruthy();
    fireEvent.scroll(scrollList as Element);
    expect(onScroll).toHaveBeenCalled();
  });

  it("renders history before current in reversed mode", () => {
    seed(StreamerConsoleViewMode.Reversed);
    render(<TrackColumn />);
    expect(screen.getByText("History Two")).toBeTruthy();
    expect(screen.getByText("History One")).toBeTruthy();
    expect(screen.getByText("Current Song")).toBeTruthy();
    expect(screen.queryByText("Second Song")).not.toBeInTheDocument();
  });

  it("deletes a queued track on delete click", async () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const buttons = screen.getAllByTitle("Удалить из очереди");
    expect(buttons.length).toBeGreaterThan(0);
    await act(async () => {
      fireEvent.click(buttons[0]!);
    });
    expect(mocks.queueDelete).toHaveBeenCalledWith("qi-2");
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual(["qi-3"]);
  });

  it("plays now on play click and shows toast", async () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const buttons = screen.getAllByTitle("Воспроизвести сейчас");
    await act(async () => {
      fireEvent.click(buttons[0]!);
    });
    expect(mocks.playNowCreate).toHaveBeenCalledWith("qi-2");
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: true })
    );
  });

  it("moves track with ArrowDown key", async () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const item = screen.getByTestId("track-item-track-2");
    await act(async () => {
      fireEvent.keyDown(item, { key: "ArrowDown" });
    });
    expect(mocks.queueReorderCreate).toHaveBeenCalledWith(
      expect.objectContaining({ queueItemId: "qi-2" })
    );
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
      "qi-3",
      "qi-2",
    ]);
  });

  it("hover does not throw", () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const item = screen.getByTestId("track-item-track-2");
    fireEvent.mouseEnter(item);
    fireEvent.mouseLeave(item);
    expect(item).toBeTruthy();
  });

  it("moves track with ArrowUp key", async () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const item = screen.getByTestId("track-item-track-3");
    await act(async () => {
      fireEvent.keyDown(item, { key: "ArrowUp" });
    });
    expect(mocks.queueReorderCreate).toHaveBeenCalledWith(
      expect.objectContaining({ queueItemId: "qi-3" })
    );
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
      "qi-3",
      "qi-2",
    ]);
  });

  it("hover на текущем треке не падает", () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const item = screen.getByTestId("track-item-track-current");
    fireEvent.mouseEnter(item);
    fireEvent.mouseLeave(item);
    expect(item).toBeTruthy();
  });

  it("в reversed-режиме кнопки очереди работают", async () => {
    seed(StreamerConsoleViewMode.Reversed);
    render(<TrackColumn />);
    const playButtons = screen.getAllByTitle("Воспроизвести сейчас");
    await act(async () => {
      fireEvent.click(playButtons[0]!);
    });
    expect(mocks.playNowCreate).toHaveBeenCalled();
  });

  it("в with-history-режиме удаление из очереди работает", async () => {
    seed(StreamerConsoleViewMode.WithHistory);
    render(<TrackColumn />);
    const buttons = screen.getAllByTitle("Удалить из очереди");
    await act(async () => {
      fireEvent.click(buttons[0]!);
    });
    expect(mocks.queueDelete).toHaveBeenCalled();
  });
});

describe("UserColumn", () => {
  it("renders current and queue users in default mode", () => {
    seed(StreamerConsoleViewMode.Default);
    render(<UserColumn />);
    expect(screen.getByTestId("user-item-user-track-current")).toBeTruthy();
    expect(screen.getByTestId("user-item-user-track-2")).toBeTruthy();
    expect(screen.getByText("user-track-2")).toBeTruthy();
  });

  it("renders history placeholders in with-history mode", () => {
    seed(StreamerConsoleViewMode.WithHistory);
    const { container } = render(<UserColumn />);
    expect(container.textContent).toContain("-");
    expect(screen.getByTestId("user-item-user-track-current")).toBeTruthy();
    fireEvent.mouseEnter(screen.getByTestId("user-item-user-track-2"));
    fireEvent.mouseLeave(screen.getByTestId("user-item-user-track-2"));
  });

  it("renders placeholders and current user in reversed mode", () => {
    seed(StreamerConsoleViewMode.Reversed);
    const onScroll = vi.fn();
    const { container } = render(<UserColumn onScroll={onScroll} />);
    expect(screen.getByTestId("user-item-user-track-current")).toBeTruthy();
    const scrollList = container.firstElementChild?.firstElementChild;
    fireEvent.scroll(scrollList as Element);
    expect(onScroll).toHaveBeenCalled();
  });

  it("renders nothing but shell without player state", () => {
    usePlayerStore.setState({
      playerState: null,
      queue: [],
      history: [],
      viewMode: StreamerConsoleViewMode.Default,
    });
    const { container } = render(<UserColumn />);
    expect(container.firstElementChild).toBeTruthy();
    expect(screen.queryByTestId("user-item-user-track-current")).toBeNull();
  });
});
