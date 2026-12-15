/* eslint-disable unicorn/no-null -- setOverlayAdapter принимает null */
import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import { buildOverlayBusHandlers } from "@/shared/api/realtime/overlayEventBus";
import { setOverlayAdapter } from "@/shared/api/realtime/overlayHub";

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => {},
}));

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: React.ReactNode }) => (
    <div>{children}</div>
  ),
}));

import HighliteMessage from "./HighliteMessage";

describe("HighliteMessage", () => {
  let adapter: FakeHubAdapter;

  beforeEach(() => {
    adapter = new FakeHubAdapter();
    adapter.connect(buildOverlayBusHandlers());
    setOverlayAdapter(adapter);
  });

  afterEach(() => {
    setOverlayAdapter(null);
  });

  it("показывает плашку после события Highlite", () => {
    render(<HighliteMessage />);

    expect(
      screen.queryByTestId("highlite-message-content")
    ).not.toBeInTheDocument();

    act(() =>
      adapter.emit("Highlite", {
        id: "highlite-1",
        message: "привет, чат",
        color: "#00ff00",
      })
    );

    expect(screen.getByTestId("highlite-message-content")).toBeTruthy();
    expect(screen.getByText("привет, чат")).toBeTruthy();
    // Ключ рендера — id сообщения: по нему удаляется конкретная плашка.
    expect(screen.getByTestId("highlite-message-content").id).toBe(
      "highlite-1"
    );
  });

  it("не дублирует плашку при повторной доставке того же сообщения", () => {
    render(<HighliteMessage />);
    const payload = {
      id: "highlite-1",
      message: "привет, чат",
      color: "#00ff00",
    };

    act(() => adapter.emit("Highlite", payload));
    act(() => adapter.emit("Highlite", payload));

    expect(screen.getAllByTestId("highlite-message-content")).toHaveLength(1);
  });

  it("показывает ник, если он пришёл в сообщении", () => {
    render(<HighliteMessage />);

    act(() =>
      adapter.emit("Highlite", {
        id: "highlite-2",
        message: { message: "текст", displayName: "MikuFan" },
        color: "#9146FF",
      })
    );

    expect(screen.getByText("MikuFan:")).toBeTruthy();
    expect(screen.getByText("текст")).toBeTruthy();
  });

  it("игнорирует событие без текста", () => {
    render(<HighliteMessage />);

    act(() => adapter.emit("Highlite", { id: "empty", message: "" }));

    expect(
      screen.queryByTestId("highlite-message-content")
    ).not.toBeInTheDocument();
  });

  it("ставит второе сообщение в очередь и показывает после истечения первого", () => {
    vi.useFakeTimers();
    try {
      render(<HighliteMessage />);

      act(() =>
        adapter.emit("Highlite", {
          id: "first",
          message: "первое",
          color: "#ffffff",
        })
      );
      act(() =>
        adapter.emit("Highlite", {
          id: "second",
          message: "второе",
          color: "#00ff00",
        })
      );
      expect(screen.getByText("первое")).toBeTruthy();
      expect(screen.queryByText("второе")).toBeNull();

      // DEV-жизнь плашки — 12000мс, затем 1000мс затухания
      act(() => {
        vi.advanceTimersByTime(12_000);
      });
      act(() => {
        vi.advanceTimersByTime(1000);
      });
      expect(screen.getByText("второе")).toBeTruthy();
      expect(screen.queryByText("первое")).toBeNull();

      act(() => {
        vi.advanceTimersByTime(13_000);
      });
      act(() => {
        vi.advanceTimersByTime(2_000);
      });
      expect(
        screen.queryByTestId("highlite-message-content")
      ).not.toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });
});
