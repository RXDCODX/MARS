import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const captured = vi.hoisted(() => ({
  handler: null as ((payload: unknown) => void) | null,
}));

vi.mock("@/shared/api/realtime/useOverlayEvent", () => ({
  useOverlayEvent: (_name: string, handler: (payload: unknown) => void) => {
    captured.handler = handler;
  },
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <button type="button" onClick={callback}>
      announce-done
    </button>
  ),
}));

vi.mock("../PyroAlerts/Alert", () => ({
  default: ({
    message,
    remove,
  }: {
    message: { mediaInfo: { id: string } };
    remove: (m: unknown) => void;
  }) => (
    <div data-testid="random-mem-alert">
      <span>{message.mediaInfo.id}</span>
      <button type="button" onClick={() => remove(message)}>
        alert-done
      </button>
    </div>
  ),
}));

vi.mock("../PyroAlerts/HighPriorityAlert", () => ({
  default: ({ message, callback }: never) => (
    <div data-testid="random-mem-high-alert">
      <span>{(message as { mediaInfo: { id: string } }).mediaInfo.id}</span>
      <button type="button" onClick={callback}>
        high-done
      </button>
    </div>
  ),
}));

import RandomMem from "./RandomMem";

const payload = (priority: string) => ({
  media: {
    mediaInfo: {
      id: "orig-id",
      fileInfo: {
        type: "Image",
        filePath: "https://example.com/meme.png",
        isLocalFile: false,
        fileName: "meme.png",
        extension: "png",
        isFileNotConvertable: false,
      },
      metaInfo: {
        twitchPointsCost: 0,
        vip: false,
        displayName: "Viewer",
        isLooped: false,
        isFreezeRequired: false,
        duration: 5,
        priority,
        volume: 80,
        isEnabled: true,
      },
      stylesInfo: { isBorder: false, isShowLetterbox: false },
      textInfo: { text: "", textColor: "#fff", keyWordsColor: "#f00" },
      positionInfo: { isProportion: true },
    },
  },
});

describe("RandomMem", () => {
  beforeEach(() => {
    captured.handler = null;
  });

  it("рендерит контейнер и announce, игнорирует пустой payload", () => {
    render(<RandomMem />);
    expect(screen.getByTestId("obs-random-mem")).toBeTruthy();
    act(() => captured.handler?.(null));
    act(() => captured.handler?.({}));
    expect(screen.queryByTestId("random-mem-alert")).toBeNull();
  });

  it("обычный приоритет показывает Alert, callback убирает", () => {
    render(<RandomMem />);
    fireEvent.click(screen.getByText("announce-done"));
    act(() => captured.handler?.(payload("Normal")));
    expect(screen.getByTestId("random-mem-alert")).toBeTruthy();
    fireEvent.click(screen.getByText("alert-done"));
    expect(screen.queryByTestId("random-mem-alert")).toBeNull();
  });

  it("высокий приоритет показывает HighPriorityAlert", () => {
    vi.useFakeTimers();
    try {
      render(<RandomMem />);
      act(() => captured.handler?.(payload("High")));
      expect(screen.getByTestId("random-mem-high-alert")).toBeTruthy();
      act(() => {
        vi.advanceTimersByTime(2000);
      });
    } finally {
      vi.useRealTimers();
    }
  });
});

describe("RandomMem (high-priority queue и наблюдатель мутаций)", () => {
  beforeEach(() => {
    captured.handler = null;
  });

  // removeHighPrior читает очередь из замыкания предыдущего рендера, поэтому
  // первый клик оставляет current прежним (queue[0] ещё содержит снятый
  // алерт), а продвигает очередь второй клик. Таймер эффекта на 2с при этом
  // отменяется cleanup-ом того же эффекта при установке current.
  it("callback HighPriorityAlert последовательно продвигает очередь", async () => {
    render(<RandomMem />);
    act(() => captured.handler?.(payload("High")));
    const firstId = screen.getByTestId("random-mem-high-alert").textContent;
    act(() => captured.handler?.(payload("High")));

    fireEvent.click(screen.getByText("high-done"));
    fireEvent.click(screen.getByText("high-done"));

    await waitFor(() => {
      expect(screen.getByTestId("random-mem-high-alert").textContent).not.toBe(
        firstId
      );
    });
  });

  it("callback HighPriorityAlert снимает последний алерт", async () => {
    render(<RandomMem />);
    act(() => captured.handler?.(payload("High")));
    expect(screen.getByTestId("random-mem-high-alert")).toBeTruthy();

    fireEvent.click(screen.getByText("high-done"));
    fireEvent.click(screen.getByText("high-done"));

    await waitFor(() => {
      expect(screen.queryByTestId("random-mem-high-alert")).toBeNull();
    });
  });

  it("MutationObserver предупреждает, если элемент с id исчез из DOM", async () => {
    vi.useFakeTimers();
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    try {
      const { container } = render(<RandomMem />);
      const host = container.firstElementChild as HTMLElement;
      const ghost = document.createElement("div");
      ghost.id = "ghost-el";
      host.append(ghost);
      await act(async () => {
        await Promise.resolve();
      });
      ghost.remove();

      await act(async () => {
        vi.advanceTimersByTime(1500);
      });

      expect(warn).toHaveBeenCalledWith(
        expect.stringContaining("id=ghost-el was not found")
      );
    } finally {
      warn.mockRestore();
      vi.useRealTimers();
    }
  });

  it("MutationObserver предупреждает о невидимом элементе с id", async () => {
    vi.useFakeTimers();
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    try {
      const { container } = render(<RandomMem />);
      const host = container.firstElementChild as HTMLElement;
      const invisible = document.createElement("div");
      invisible.id = "invisible-el";
      host.append(invisible);
      await act(async () => {
        await Promise.resolve();
      });

      await act(async () => {
        vi.advanceTimersByTime(1500);
      });

      expect(warn).toHaveBeenCalledWith(
        expect.stringContaining("id=invisible-el is not visible")
      );
      invisible.remove();
    } finally {
      warn.mockRestore();
      vi.useRealTimers();
    }
  });
});
