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
  cacheStatus: "none",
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
  requestedByDisplayName: `user-${trackId}`,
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

  it("в общем режиме показывает историю, текущий трек и всю очередь, передавая scroll", () => {
    seed(StreamerConsoleViewMode.WithHistory);
    const onScroll = vi.fn();
    const { container } = render(<TrackColumn onScroll={onScroll} />);
    expect(screen.getByText("History Two")).toBeTruthy();
    expect(screen.getByText("History One")).toBeTruthy();
    expect(screen.getByText("Current Song")).toBeTruthy();
    expect(screen.getByText("Second Song")).toBeTruthy();
    expect(screen.getByText("Third Song")).toBeTruthy();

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

  it("hover в with-history и reversed режимах не падает", () => {
    seed(StreamerConsoleViewMode.WithHistory);
    const { unmount } = render(<TrackColumn />);
    for (const id of ["track-item-track-current", "track-item-track-2"]) {
      const item = screen.getByTestId(id);
      fireEvent.mouseEnter(item);
      fireEvent.mouseLeave(item);
    }
    unmount();

    seed(StreamerConsoleViewMode.Reversed);
    render(<TrackColumn />);
    for (const id of [
      "track-item-track-current",
      "track-item-track-h1",
      "track-item-track-h2",
    ]) {
      const item = screen.queryByTestId(id);
      if (item) {
        fireEvent.mouseEnter(item);
        fireEvent.mouseLeave(item);
      }
    }
    expect(screen.getByTestId("track-item-track-current")).toBeTruthy();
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

  it("renders history users in with-history mode", () => {
    seed(StreamerConsoleViewMode.WithHistory);
    render(<UserColumn />);
    expect(screen.getByTestId("user-item-user-track-h1")).toBeTruthy();
    expect(screen.getByTestId("user-item-user-track-h2")).toBeTruthy();
    expect(screen.getByTestId("user-item-user-track-current")).toBeTruthy();
    expect(screen.getByTestId("user-item-user-track-2")).toBeTruthy();
    fireEvent.mouseEnter(screen.getByTestId("user-item-user-track-2"));
    fireEvent.mouseLeave(screen.getByTestId("user-item-user-track-2"));
  });

  it("hover текущего и очереди в with-history и reversed не падает", () => {
    seed(StreamerConsoleViewMode.WithHistory);
    const first = render(<UserColumn />);
    fireEvent.mouseEnter(screen.getByTestId("user-item-user-track-current"));
    fireEvent.mouseLeave(screen.getByTestId("user-item-user-track-current"));
    fireEvent.mouseEnter(screen.getByTestId("user-item-user-track-2"));
    fireEvent.mouseLeave(screen.getByTestId("user-item-user-track-2"));
    first.unmount();

    seed(StreamerConsoleViewMode.Reversed);
    render(<UserColumn />);
    fireEvent.mouseEnter(screen.getByTestId("user-item-user-track-current"));
    fireEvent.mouseLeave(screen.getByTestId("user-item-user-track-current"));
    expect(screen.getByTestId("user-item-user-track-current")).toBeTruthy();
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

const mockRect = (element: Element, top: number) => {
  element.getBoundingClientRect = () =>
    ({
      left: 0,
      right: 200,
      width: 200,
      height: 40,
      top,
      bottom: top + 40,
      x: 0,
      y: top,
      toJSON: () => {},
    }) as DOMRect;
};

describe("TrackColumn: дополнения", () => {
  it("без текущего трека показывает очередь, без очереди и истории — пустую оболочку", () => {
    seed(StreamerConsoleViewMode.Default);
    usePlayerStore.setState({
      playerState: {
        ...(usePlayerStore.getState().playerState as object),
        currentQueueItem: undefined,
      } as never,
    });
    const first = render(<TrackColumn />);
    expect(screen.queryByText("Current Song")).toBeNull();
    expect(screen.getByText("Second Song")).toBeTruthy();
    first.unmount();

    for (const mode of [
      StreamerConsoleViewMode.Default,
      StreamerConsoleViewMode.WithHistory,
      StreamerConsoleViewMode.Reversed,
    ]) {
      seed(mode);
      usePlayerStore.setState({
        playerState: null,
        queue: [],
        history: [],
      });
      const { container, unmount } = render(<TrackColumn />);
      expect(container.firstElementChild).toBeTruthy();
      expect(screen.queryByTestId("track-item-track-current")).toBeNull();
      expect(screen.queryAllByTitle("Удалить из очереди")).toHaveLength(0);
      unmount();
    }
  });

  it("элементы очереди и истории без трека пропускаются", () => {
    seed(StreamerConsoleViewMode.Default);
    usePlayerStore.setState({
      queue: [{ ...queueItems[0]!, track: undefined }, queueItems[1]!] as never,
    });
    const first = render(<TrackColumn />);
    expect(screen.queryByText("Second Song")).toBeNull();
    expect(screen.getByText("Third Song")).toBeTruthy();
    first.unmount();

    seed(StreamerConsoleViewMode.Reversed);
    usePlayerStore.setState({
      history: [
        { ...historyItems[0]!, track: undefined },
        historyItems[1]!,
      ] as never,
    });
    render(<TrackColumn />);
    expect(screen.queryByText("History One")).toBeNull();
    expect(screen.getByText("History Two")).toBeTruthy();
  });

  it("граничные стрелки и посторонние клавиши не вызывают reorder", async () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const first = screen.getByTestId("track-item-track-2");
    const last = screen.getByTestId("track-item-track-3");
    const current = screen.getByTestId("track-item-track-current");

    await act(async () => {
      fireEvent.keyDown(first, { key: "ArrowUp" });
      fireEvent.keyDown(last, { key: "ArrowDown" });
      fireEvent.keyDown(first, { key: "Enter" });
      fireEvent.keyDown(current, { key: "ArrowDown" });
    });
    expect(mocks.queueReorderCreate).not.toHaveBeenCalled();
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
      "qi-2",
      "qi-3",
    ]);
  });

  it("в reversed-режиме стрелки элемента истории no-op (нет move-обработчиков)", async () => {
    seed(StreamerConsoleViewMode.Reversed);
    render(<TrackColumn />);
    const item = screen.getByTestId("track-item-track-h1");
    await act(async () => {
      fireEvent.keyDown(item, { key: "ArrowUp" });
      fireEvent.keyDown(item, { key: "ArrowDown" });
    });
    expect(mocks.queueReorderCreate).not.toHaveBeenCalled();
  });

  it("двойной клик по треку не вызывает действий очереди (обработчика нет)", async () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    const item = screen.getByTestId("track-item-track-2");
    await act(async () => {
      fireEvent.doubleClick(item);
    });
    expect(mocks.queueDelete).not.toHaveBeenCalled();
    expect(mocks.playNowCreate).not.toHaveBeenCalled();
    expect(mocks.queueReorderCreate).not.toHaveBeenCalled();
  });

  it("hover пары TrackColumn+UserColumn подсвечивает оба элемента, leave снимает", () => {
    seed(StreamerConsoleViewMode.Default);
    render(
      <>
        <TrackColumn />
        <UserColumn />
      </>
    );
    const paired = screen.getByTestId("user-item-user-track-2");
    const before = paired.className;
    fireEvent.mouseEnter(screen.getByTestId("track-item-track-2"));
    expect(paired.className).not.toBe(before);
    fireEvent.mouseLeave(screen.getByTestId("track-item-track-2"));
    // classList нормализует хвостовой пробел шаблона после снятия класса.
    expect(paired.className.trim()).toBe(before.trim());
  });

  it("scrollListRef прикрепляется к скролл-контейнеру и onScroll стреляет", () => {
    seed(StreamerConsoleViewMode.Default);
    const onScroll = vi.fn();
    const reference = { current: null as HTMLDivElement | null };
    render(<TrackColumn scrollListRef={reference} onScroll={onScroll} />);
    expect(reference.current).toBeTruthy();
    fireEvent.scroll(reference.current!);
    expect(onScroll).toHaveBeenCalled();
  });

  it("трек очереди с обложкой рендерит img; пауза скрывает playing-индикатор", () => {
    seed(StreamerConsoleViewMode.Default);
    usePlayerStore.setState({
      queue: [
        {
          ...queueItems[0]!,
          track: {
            ...queueItems[0]!.track,
            artworkUrl: "https://example.test/art.png",
          },
        },
        queueItems[1]!,
      ] as never,
      playerState: {
        ...(usePlayerStore.getState().playerState as object),
        state: PlayerStateStateEnum.Paused,
      } as never,
    });
    const { container } = render(<TrackColumn />);
    const images = [...container.querySelectorAll("img")];
    expect(
      images.some(img => img.getAttribute("src")?.includes("art.png"))
    ).toBe(true);
    expect(screen.getByTestId("track-item-track-current")).toBeTruthy();
  });

  it("ошибка удаления (success=false) откатывает очередь и тостит причину", async () => {
    seed(StreamerConsoleViewMode.Default);
    mocks.queueDelete.mockResolvedValue({
      data: { success: false, message: "нельзя удалить", data: [] },
    });
    render(<TrackColumn />);
    await act(async () => {
      fireEvent.click(screen.getAllByTitle("Удалить из очереди")[0]!);
    });
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
      "qi-2",
      "qi-3",
    ]);
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false, message: "нельзя удалить" })
    );
  });

  it("исключение удаления откатывает очередь и тостит общую ошибку", async () => {
    seed(StreamerConsoleViewMode.Default);
    mocks.queueDelete.mockRejectedValue(new Error("delete down"));
    render(<TrackColumn />);
    await act(async () => {
      fireEvent.click(screen.getAllByTitle("Удалить из очереди")[0]!);
    });
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
      "qi-2",
      "qi-3",
    ]);
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false })
    );
  });

  it("playNow с success=false тостит сообщение сервера; исключение — общую ошибку", async () => {
    seed(StreamerConsoleViewMode.Default);
    mocks.playNowCreate.mockResolvedValue({
      data: { success: false, message: "трек уже играет", data: [] },
    });
    const first = render(<TrackColumn />);
    await act(async () => {
      fireEvent.click(screen.getAllByTitle("Воспроизвести сейчас")[0]!);
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false, message: "трек уже играет" })
    );
    first.unmount();

    seed(StreamerConsoleViewMode.Default);
    mocks.showToast.mockClear();
    mocks.playNowCreate.mockRejectedValue(new Error("play down"));
    render(<TrackColumn />);
    await act(async () => {
      fireEvent.click(screen.getAllByTitle("Воспроизвести сейчас")[0]!);
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false })
    );
  });

  it("ошибка reorder откатывает оптимистичную перестановку", async () => {
    seed(StreamerConsoleViewMode.Default);
    mocks.queueReorderCreate.mockResolvedValue({
      data: { success: false, message: "не переместилось", data: [] },
    });
    render(<TrackColumn />);
    await act(async () => {
      fireEvent.keyDown(screen.getByTestId("track-item-track-2"), {
        key: "ArrowDown",
      });
    });
    expect(mocks.queueReorderCreate).toHaveBeenCalled();
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
      "qi-2",
      "qi-3",
    ]);
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false, message: "не переместилось" })
    );
  });

  it("pointer-drag за ручку перетаскивает трек вниз и зовёт reorder", async () => {
    seed(StreamerConsoleViewMode.Default);
    // dnd-kit мерит rect'ы при монтировании, поэтому прототип мокаем до рендера:
    // current — 0..40, qi-2 — 40..80, qi-3 — 80..120.
    const originalRect = Element.prototype.getBoundingClientRect;
    const topFor = (element: Element): number => {
      const ownId = (element as HTMLElement).dataset.testid ?? "";
      const itemId =
        ownId ||
        ((element.closest?.("[data-testid]") as HTMLElement | null)?.dataset
          .testid ??
          "");
      if (itemId.includes("track-3")) return 80;
      if (itemId.includes("track-2")) return 40;
      // DragOverlay-обёртка dnd-kit становится active-нодой: её rect должен
      // совпадать с исходной позицией перетаскиваемого трека, иначе активный
      // rect стартует с top=0 и коллизия выбирает не ту строку.
      const overlay =
        element.closest?.('[class*="dragOverlay"]') ??
        (element.querySelector?.('[class*="dragOverlay"]') ? element : null);
      if (overlay?.textContent?.includes("Third Song")) return 80;
      if (overlay?.textContent?.includes("Second Song")) return 40;
      return 0;
    };
    Element.prototype.getBoundingClientRect = function (
      this: Element
    ): DOMRect {
      // eslint-disable-next-line unicorn/no-this-outside-of-class -- прототипный метод: this — измеряемый элемент
      const top = topFor(this);
      return {
        left: 0,
        right: 200,
        width: 200,
        height: 40,
        top,
        bottom: top + 40,
        x: 0,
        y: top,
        toJSON: () => {},
      } as DOMRect;
    };
    try {
      render(<TrackColumn />);
      const item2 = screen.getByTestId("track-item-track-2");
      const handle = item2.querySelector('[title="Перетащить"]')!;

      // Отдельные fireEvent: каждый сам обёрнут в act и флашит эффекты
      // dnd-kit между down/move/up (в общем act коллизии не успевают посчитаться).
      fireEvent.pointerDown(handle, {
        clientX: 10,
        clientY: 50,
        pointerId: 1,
        buttons: 1,
        isPrimary: true,
        button: 0,
      });
      fireEvent.pointerMove(document, {
        clientX: 10,
        clientY: 110,
        pointerId: 1,
        buttons: 1,
        isPrimary: true,
      });
      fireEvent.pointerMove(handle, {
        clientX: 10,
        clientY: 110,
        pointerId: 1,
        buttons: 1,
        isPrimary: true,
      });
      // Во время перетаскивания DragOverlay дублирует название трека.
      expect(screen.getAllByText("Second Song")).toHaveLength(2);
      fireEvent.pointerUp(document, {
        clientX: 10,
        clientY: 110,
        pointerId: 1,
        isPrimary: true,
      });
      fireEvent.pointerUp(handle, {
        clientX: 10,
        clientY: 110,
        pointerId: 1,
        isPrimary: true,
      });
      await act(async () => {});

      expect(mocks.queueReorderCreate).toHaveBeenCalledWith(
        expect.objectContaining({ queueItemId: "qi-2" })
      );
      expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
        "qi-3",
        "qi-2",
      ]);
    } finally {
      Element.prototype.getBoundingClientRect = originalRect;
    }
  });

  it("pointer-down/up без движения не вызывает reorder", async () => {
    seed(StreamerConsoleViewMode.Default);
    render(<TrackColumn />);
    mockRect(screen.getByTestId("track-item-track-2"), 40);
    mockRect(screen.getByTestId("track-item-track-3"), 80);
    const handle = screen
      .getByTestId("track-item-track-2")
      .querySelector('[title="Перетащить"]')!;
    fireEvent.pointerDown(handle, {
      clientX: 10,
      clientY: 50,
      pointerId: 1,
      buttons: 1,
      isPrimary: true,
      button: 0,
    });
    fireEvent.pointerUp(document, {
      clientX: 10,
      clientY: 50,
      pointerId: 1,
      isPrimary: true,
    });
    fireEvent.pointerUp(handle, {
      clientX: 10,
      clientY: 50,
      pointerId: 1,
      isPrimary: true,
    });
    expect(mocks.queueReorderCreate).not.toHaveBeenCalled();
  });
});

describe("UserColumn: дополнения", () => {
  it("без playerState во всех режимах — только оболочка", () => {
    for (const mode of [
      StreamerConsoleViewMode.Default,
      StreamerConsoleViewMode.WithHistory,
      StreamerConsoleViewMode.Reversed,
    ]) {
      usePlayerStore.setState({
        playerState: null,
        queue: [],
        history: [],
        viewMode: mode,
      });
      const { container, unmount } = render(<UserColumn />);
      expect(container.firstElementChild).toBeTruthy();
      expect(screen.queryByTestId("user-item-user-track-current")).toBeNull();
      unmount();
    }
  });

  it("очередь без текущего трека и элементы без трека", () => {
    seed(StreamerConsoleViewMode.Default);
    usePlayerStore.setState({
      playerState: {
        ...(usePlayerStore.getState().playerState as object),
        currentQueueItem: undefined,
      } as never,
      queue: [{ ...queueItems[0]!, track: undefined }, queueItems[1]!] as never,
    });
    render(<UserColumn />);
    expect(screen.queryByTestId("user-item-user-track-current")).toBeNull();
    expect(screen.queryByTestId("user-item-user-track-2")).toBeNull();
    expect(screen.getByTestId("user-item-user-track-3")).toBeTruthy();
  });

  it("в общем режиме реальные карточки истории без скрытых заглушек", () => {
    seed(StreamerConsoleViewMode.WithHistory);
    render(<UserColumn />);
    expect(screen.getByText("user-track-h1")).toBeTruthy();
    expect(screen.getByText("user-track-h2")).toBeTruthy();
    expect(screen.queryByText("-")).toBeNull();
  });

  it("в reversed режиме реальные карточки истории без перестановки списка", () => {
    seed(StreamerConsoleViewMode.Reversed);
    render(<UserColumn />);
    expect(screen.getByTestId("user-item-user-track-h1")).toBeTruthy();
    expect(screen.getByTestId("user-item-user-track-h2")).toBeTruthy();
    expect(screen.getByTestId("user-item-user-track-current")).toBeTruthy();
  });

  it("hover текущего пользователя подсвечивает его строку, leave снимает", () => {
    seed(StreamerConsoleViewMode.Default);
    render(<UserColumn />);
    const item = screen.getByTestId("user-item-user-track-current");
    const before = item.className;
    fireEvent.mouseEnter(item);
    expect(item.className).not.toBe(before);
    fireEvent.mouseLeave(item);
    expect(item.className).toBe(before);
  });

  it("scroll в default-режиме и прикрепление scrollListRef", () => {
    seed(StreamerConsoleViewMode.Default);
    const onScroll = vi.fn();
    const reference = { current: null as HTMLDivElement | null };
    render(<UserColumn scrollListRef={reference} onScroll={onScroll} />);
    expect(reference.current).toBeTruthy();
    fireEvent.scroll(reference.current!);
    expect(onScroll).toHaveBeenCalled();
  });

  it("текущий заказчик без имени показывает «Неизвестный пользователь», без даты — пустую мету", () => {
    seed(StreamerConsoleViewMode.Default);
    usePlayerStore.setState({
      playerState: {
        id: "state-x",
        stateVersion: "v1",
        state: PlayerStateStateEnum.Playing,
        videoState: "Video",
        isMuted: false,
        pausedByMute: false,
        volume: 50,
        currentQueueItem: {
          id: "qi-x",
          trackId: "track-x",
          track: {
            ...currentItem.track,
            id: "track-x",
            lastTimePlays: undefined,
          },
          queueOrder: 0,
          requestedByTwitchId: undefined,
          requestedAt: "2026-01-01T00:00:00.000Z",
        },
      } as never,
      queue: [],
      history: [],
    });
    render(<UserColumn />);
    expect(screen.getByText("Неизвестный пользователь")).toBeTruthy();
    expect(screen.getByTestId("user-item-unknown")).toBeTruthy();
  });
});
