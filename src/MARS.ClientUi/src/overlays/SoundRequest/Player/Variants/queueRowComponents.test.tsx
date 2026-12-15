/* eslint-disable unicorn/no-null -- null в deletingId/playingNowId повторяет типы пропсов строк */
import "@testing-library/jest-dom/vitest";

import { fireEvent, render, screen, within } from "@testing-library/react";
import type { ComponentProps } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type { QueueItem } from "@/shared/api";

import { BentoQueueRows } from "./Bento/BentoQueueRows";
import { DeckCueList } from "./Deck/DeckCueList";
import { HudQueueStream } from "./Hud/HudQueueStream";
import { RailQueueRow } from "./Rail/RailQueueRow";
import { TabbedHistoryCard } from "./Tabbed/TabbedHistoryCard";
import { TabbedQueueTable } from "./Tabbed/TabbedQueueTable";

const makeItem = (
  id: string,
  trackName: string,
  artworkUrl?: string
): QueueItem =>
  ({
    id,
    trackId: `track-${id}`,
    queueOrder: 1,
    requestedByTwitchId: `user-${id}`,
    requestedAt: "2026-01-01T10:30:00.000Z",
    track: {
      id: `track-${id}`,
      trackName,
      authors: ["Author"],
      duration: "PT3M00S",
      url: `https://example.test/${id}`,
      artworkUrl,
      lastTimePlays: "2026-01-01T00:00:00.000Z",
      isDeleted: false,
      createdAt: "2026-01-01T00:00:00.000Z",
      updatedAt: "2026-01-01T00:00:00.000Z",
      title: trackName,
    },
  }) as QueueItem;

const itemA = makeItem("qi-a", "Alpha Song", "https://example.test/a.png");
const itemB = makeItem("qi-b", "Beta Song");

const handlers = {
  onDelete: vi.fn(),
  onPlayNow: vi.fn(),
  onMoveUp: vi.fn(),
  onMoveDown: vi.fn(),
};

beforeEach(() => {
  vi.clearAllMocks();
});

function expectRowButtons(row: HTMLElement, trackName: string, id: string) {
  fireEvent.click(
    within(row).getByRole("button", {
      name: new RegExp(`Поднять «${trackName}» в очереди`),
    })
  );
  expect(handlers.onMoveUp).toHaveBeenCalledWith(id);

  fireEvent.click(
    within(row).getByRole("button", {
      name: new RegExp(`Опустить «${trackName}» в очереди`),
    })
  );
  expect(handlers.onMoveDown).toHaveBeenCalledWith(id);

  fireEvent.click(
    within(row).getByRole("button", {
      name: new RegExp(`Запустить «${trackName}» сейчас`),
    })
  );
  expect(handlers.onPlayNow).toHaveBeenCalledWith(id);

  fireEvent.click(
    within(row).getByRole("button", {
      name: new RegExp(`Убрать «${trackName}» из очереди`),
    })
  );
  expect(handlers.onDelete).toHaveBeenCalledWith(id);
}

const formatRequestTime = (value: string) => (value === "bad" ? "—" : "10:30");

describe("TabbedQueueTable (прямой рендер)", () => {
  it("пустой список показывает заметку", () => {
    render(
      <TabbedQueueTable
        items={[]}
        formatRequestTime={formatRequestTime}
        deletingId={null}
        playingNowId={null}
        {...handlers}
      />
    );
    expect(screen.getByText(/Очередь пуста/)).toBeInTheDocument();
  });

  it("строки вызывают все четыре обработчика; битая дата форматируется", () => {
    const badDate = { ...itemB, requestedAt: "bad" } as QueueItem;
    render(
      <TabbedQueueTable
        items={[itemA, badDate]}
        formatRequestTime={formatRequestTime}
        deletingId={null}
        playingNowId={null}
        {...handlers}
      />
    );
    expectRowButtons(
      screen.getByTestId("tabbed-row-qi-a"),
      "Alpha Song",
      "qi-a"
    );
    expectRowButtons(
      screen.getByTestId("tabbed-row-qi-b"),
      "Beta Song",
      "qi-b"
    );
    expect(screen.getByTestId("tabbed-row-qi-b").textContent).toContain("—");
  });

  it("deletingId/playingNowId отключают соответствующие кнопки строки", () => {
    render(
      <TabbedQueueTable
        items={[itemA, itemB]}
        formatRequestTime={formatRequestTime}
        deletingId="qi-a"
        playingNowId="qi-b"
        {...handlers}
      />
    );
    const rowA = screen.getByTestId("tabbed-row-qi-a");
    const rowB = screen.getByTestId("tabbed-row-qi-b");
    expect(
      within(rowA).getByRole("button", { name: /Убрать «Alpha Song»/ })
    ).toBeDisabled();
    expect(
      within(rowA).getByRole("button", { name: /Запустить «Alpha Song»/ })
    ).not.toBeDisabled();
    expect(
      within(rowB).getByRole("button", { name: /Запустить «Beta Song»/ })
    ).toBeDisabled();
    expect(
      within(rowB).getByRole("button", { name: /Убрать «Beta Song»/ })
    ).not.toBeDisabled();
  });
});

const renderRailRow = (
  properties: Partial<ComponentProps<typeof RailQueueRow>> = {}
) =>
  render(
    <table>
      <tbody>
        <RailQueueRow item={itemA} position={3} {...handlers} {...properties} />
      </tbody>
    </table>
  );

describe("RailQueueRow (прямой рендер)", () => {
  it("очередная строка вызывает все четыре обработчика", () => {
    renderRailRow();
    expect(screen.getByTestId("rail-row-qi-a").textContent).toContain("3");
    expectRowButtons(screen.getByTestId("rail-row-qi-a"), "Alpha Song", "qi-a");
  });

  it("строка истории показывает только playNow", () => {
    renderRailRow({ isHistory: true });
    const row = screen.getByTestId("rail-row-qi-a");
    expect(
      within(row).queryByRole("button", { name: /Поднять/ })
    ).not.toBeInTheDocument();
    expect(
      within(row).queryByRole("button", { name: /Опустить/ })
    ).not.toBeInTheDocument();
    expect(
      within(row).queryByRole("button", { name: /Убрать/ })
    ).not.toBeInTheDocument();
    fireEvent.click(
      within(row).getByRole("button", { name: /Запустить «Alpha Song»/ })
    );
    expect(handlers.onPlayNow).toHaveBeenCalledWith("qi-a");
  });

  it("isDeleting/isPlayNowPending отключают кнопки", () => {
    renderRailRow({ isDeleting: true, isPlayNowPending: true });
    const row = screen.getByTestId("rail-row-qi-a");
    expect(
      within(row).getByRole("button", { name: /Убрать «Alpha Song»/ })
    ).toBeDisabled();
    expect(
      within(row).getByRole("button", { name: /Запустить «Alpha Song»/ })
    ).toBeDisabled();
  });
});

describe("BentoQueueRows (прямой рендер)", () => {
  it("пустой список показывает заметку плитки", () => {
    render(
      <BentoQueueRows
        items={[]}
        deletingId={null}
        playingNowId={null}
        {...handlers}
      />
    );
    expect(screen.getByText("Очередь пуста.")).toBeInTheDocument();
  });

  it("строки вызывают обработчики и уважают pending-состояния", () => {
    render(
      <BentoQueueRows
        items={[itemA, itemB]}
        deletingId="qi-b"
        playingNowId="qi-a"
        {...handlers}
      />
    );
    // qi-a: play отключён (playingNowId), остальные кнопки кликабельны.
    const rowA = screen.getByTestId("bento-row-qi-a");
    expect(
      within(rowA).getByRole("button", { name: /Запустить «Alpha Song»/ })
    ).toBeDisabled();
    fireEvent.click(
      within(rowA).getByRole("button", { name: /Поднять «Alpha Song»/ })
    );
    expect(handlers.onMoveUp).toHaveBeenCalledWith("qi-a");

    const rowB = screen.getByTestId("bento-row-qi-b");
    expect(
      within(rowB).getByRole("button", { name: /Убрать «Beta Song»/ })
    ).toBeDisabled();
    fireEvent.click(
      within(rowB).getByRole("button", { name: /Запустить «Beta Song»/ })
    );
    expect(handlers.onPlayNow).toHaveBeenCalledWith("qi-b");
  });
});

describe("DeckCueList (прямой рендер)", () => {
  it("пустая очередь показывает пустую cue-подсказку и счётчик", () => {
    render(
      <DeckCueList
        items={[]}
        deletingId={null}
        playingNowId={null}
        {...handlers}
      />
    );
    expect(screen.getByText(/Очередь пуста/)).toBeInTheDocument();
    expect(screen.getByText(/00 IN QUEUE/)).toBeInTheDocument();
  });

  it("строки вызывают все четыре обработчика и уважают pending", () => {
    render(
      <DeckCueList
        items={[itemA, itemB]}
        deletingId="qi-a"
        playingNowId="qi-b"
        {...handlers}
      />
    );
    expect(screen.getByText(/02 IN QUEUE/)).toBeInTheDocument();
    const rowA = screen.getByTestId("deck-row-qi-a");
    expect(
      within(rowA).getByRole("button", { name: /Убрать «Alpha Song»/ })
    ).toBeDisabled();
    fireEvent.click(
      within(rowA).getByRole("button", { name: /Опустить «Alpha Song»/ })
    );
    expect(handlers.onMoveDown).toHaveBeenCalledWith("qi-a");

    const rowB = screen.getByTestId("deck-row-qi-b");
    expect(
      within(rowB).getByRole("button", { name: /Запустить «Beta Song»/ })
    ).toBeDisabled();
    fireEvent.click(
      within(rowB).getByRole("button", { name: /Поднять «Beta Song»/ })
    );
    expect(handlers.onMoveUp).toHaveBeenCalledWith("qi-b");
    fireEvent.click(
      within(rowB).getByRole("button", { name: /Убрать «Beta Song»/ })
    );
    expect(handlers.onDelete).toHaveBeenCalledWith("qi-b");
  });
});

describe("HudQueueStream (прямой рендер)", () => {
  it("пустой поток показывает заглушку", () => {
    render(
      <HudQueueStream
        items={[]}
        deletingId={null}
        playingNowId={null}
        {...handlers}
      />
    );
    expect(screen.getByText(/ПОТОК ПУСТ/)).toBeInTheDocument();
  });

  it("строки вызывают все четыре обработчика и уважают pending", () => {
    render(
      <HudQueueStream
        items={[itemA, itemB]}
        deletingId="qi-b"
        playingNowId="qi-a"
        {...handlers}
      />
    );
    const rowA = screen.getByTestId("hud-row-qi-a");
    expect(
      within(rowA).getByRole("button", { name: /Запустить «Alpha Song»/ })
    ).toBeDisabled();
    fireEvent.click(
      within(rowA).getByRole("button", { name: /Поднять «Alpha Song»/ })
    );
    expect(handlers.onMoveUp).toHaveBeenCalledWith("qi-a");

    const rowB = screen.getByTestId("hud-row-qi-b");
    expect(
      within(rowB).getByRole("button", { name: /Убрать «Beta Song»/ })
    ).toBeDisabled();
    fireEvent.click(
      within(rowB).getByRole("button", { name: /Запустить «Beta Song»/ })
    );
    expect(handlers.onPlayNow).toHaveBeenCalledWith("qi-b");
  });
});

describe("TabbedHistoryCard (прямой рендер)", () => {
  it("клик по play вызывает onPlayNow с id элемента истории", () => {
    render(<TabbedHistoryCard item={itemA} onPlayNow={handlers.onPlayNow} />);
    fireEvent.click(
      screen.getByRole("button", { name: /Запустить «Alpha Song» сейчас/ })
    );
    expect(handlers.onPlayNow).toHaveBeenCalledWith("qi-a");
  });

  it("без обложки показывает fallback и pending отключает кнопку", () => {
    render(
      <TabbedHistoryCard
        item={itemB}
        onPlayNow={handlers.onPlayNow}
        isPlayNowPending
      />
    );
    expect(screen.getByTestId("tabbed-history-qi-b")).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: /Запустить «Beta Song» сейчас/ })
    ).toBeDisabled();
  });
});
