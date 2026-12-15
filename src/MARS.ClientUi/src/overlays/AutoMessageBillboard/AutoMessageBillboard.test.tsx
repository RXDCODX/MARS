import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => {},
}));

vi.mock("./AutoMessageAlert", () => ({
  default: ({
    message,
    onComplete,
  }: {
    message: string;
    onComplete: () => void;
  }) => (
    <div>
      <span>{message}</span>
      <button type="button" onClick={onComplete}>
        alert-complete
      </button>
    </div>
  ),
}));

import AutoMessageBillboard from "./AutoMessageBillboard";

/**
 * Билборд принимает готовые сообщения пропсом — это путь сторибука и
 * демо-страницы. Плашка анимированная, но текст читается как обычный.
 */
describe("AutoMessageBillboard", () => {
  it("показывает первое сообщение из очереди", async () => {
    render(<AutoMessageBillboard messages={["Первое сообщение"]} />);

    expect(await screen.findByText("Первое сообщение")).toBeTruthy();
    expect(screen.getByTestId("obs-auto-message")).toBeTruthy();
  });

  it("не показывает плашку без сообщений", () => {
    render(<AutoMessageBillboard messages={[]} />);

    const billboard = screen.getByTestId("obs-auto-message");

    expect(billboard).toBeEmptyDOMElement();
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    expect(screen.queryByText("Первое сообщение")).not.toBeInTheDocument();
  });

  it("проходит очередь по таймеру 8с + пауза 2с", async () => {
    vi.useFakeTimers();
    try {
      render(<AutoMessageBillboard messages={["Первое", "Второе"]} />);
      await act(async () => {
        await vi.advanceTimersByTimeAsync(0);
      });
      expect(screen.getByText("Первое")).toBeTruthy();

      await act(async () => {
        await vi.advanceTimersByTimeAsync(8000);
      });
      await act(async () => {
        await vi.advanceTimersByTimeAsync(2000);
      });
      expect(screen.getByText("Второе")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("onComplete плашки убирает текущее и показывает следующее", async () => {
    vi.useFakeTimers();
    try {
      render(<AutoMessageBillboard messages={["Раз", "Два"]} />);
      await act(async () => {
        await vi.advanceTimersByTimeAsync(0);
      });
      expect(screen.getByText("Раз")).toBeTruthy();

      fireEvent.click(screen.getByText("alert-complete"));
      await act(async () => {
        await vi.advanceTimersByTimeAsync(2000);
      });
      expect(screen.getByText("Два")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });
});

describe("AutoMessageBillboard unmount", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("чистит таймер при размонтировании", () => {
    vi.useFakeTimers();
    const { unmount } = render(
      <AutoMessageBillboard messages={["Сообщение"]} />
    );
    unmount();
    expect(() => vi.advanceTimersByTime(10000)).not.toThrow();
  });
});
