import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  handleDeleteFromQueue: vi.fn(),
  deletingId: null as string | null,
}));

vi.mock("@/overlays/SoundRequest/Player/hooks", () => ({
  useQueueActions: () => ({
    handleDeleteFromQueue: mocks.handleDeleteFromQueue,
    deletingId: mocks.deletingId,
  }),
  useQueueWaitLabels: () => () => null,
  useTwitchUserProfile: () => null,
  resolveTwitchDisplayName: (
    displayName?: string,
    _profile?: unknown,
    twitchId?: string
  ) => displayName?.trim() || twitchId?.trim() || "Неизвестный пользователь",
}));

import { usePlayerStore } from "../../stores/usePlayerStore";
import { QueueList } from "./QueueList";

const item = (id: string, name: string) =>
  ({
    id,
    track: { id: `track-${id}`, trackName: name, duration: "3:00" },
    requestedByTwitchId: "user-1",
  }) as never;

describe("QueueList", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.deletingId = null;
    usePlayerStore.setState({
      queue: [item("qi-1", "Song One"), item("qi-2", "Song Two")],
      loading: false,
    });
  });

  it("рендерит заголовок с числом и элементы очереди", () => {
    render(<QueueList title="Очередь" />);
    expect(screen.getByText("Очередь (2)")).toBeTruthy();
    expect(screen.getByText("Song One")).toBeTruthy();
    expect(screen.getByText("Song Two")).toBeTruthy();
  });

  it("limit обрезает список", () => {
    render(<QueueList title="Очередь" limit={1} />);
    expect(screen.getByText("Song One")).toBeTruthy();
    expect(screen.queryByText("Song Two")).toBeNull();
  });

  it("пустая очередь показывает заглушку", () => {
    usePlayerStore.setState({ queue: [] });
    render(<QueueList title="Очередь" />);
    expect(screen.getByText("Очередь пуста")).toBeTruthy();
  });

  it("collapsible сворачивает и разворачивает список по заголовку", () => {
    render(<QueueList title="Очередь" collapsible defaultExpanded={false} />);
    expect(screen.queryByText("Song One")).toBeNull();
    fireEvent.click(screen.getByText("Очередь (2)"));
    expect(screen.getByText("Song One")).toBeTruthy();
    fireEvent.click(screen.getByText("Очередь (2)"));
    expect(screen.queryByText("Song One")).toBeNull();
  });
});
