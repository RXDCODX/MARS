import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("./AutoMessageBillboard", () => ({
  default: ({ messages }: { messages?: string[] }) => (
    <div
      data-testid="mock-billboard"
      data-messages={messages === undefined ? "undefined" : messages.join("|")}
    />
  ),
}));

import AutoMessageBillboardTest from "./AutoMessageBillboardTest";

function billboardMessages(): string {
  return screen.getByTestId("mock-billboard").dataset.messages ?? "";
}

describe("AutoMessageBillboardTest", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("renders controls, initial queue and storybook mode by default", () => {
    render(<AutoMessageBillboardTest />);

    expect(screen.getByTestId("obs-auto-message-test")).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Тест AutoMessageBillboard" })
    ).toBeTruthy();
    expect(screen.getByText(/Текущий режим: storybook/)).toBeTruthy();
    expect(screen.getByText(/Сообщений в очереди: 5/)).toBeTruthy();
    expect(billboardMessages()).toContain("Привет всем! Как дела?");
    expect(billboardMessages()).toContain("Донатеры - вы лучшие!");
  });

  it("adds a message and clears the queue", () => {
    render(<AutoMessageBillboardTest />);

    fireEvent.click(screen.getByRole("button", { name: "Добавить сообщение" }));
    expect(screen.getByText(/Сообщений в очереди: 6/)).toBeTruthy();
    expect(billboardMessages()).toContain("Тестовое сообщение");

    fireEvent.click(screen.getByRole("button", { name: "Очистить очередь" }));
    expect(screen.getByText(/Сообщений в очереди: 0/)).toBeTruthy();
    expect(billboardMessages()).toBe("");
  });

  it("switches to signalr mode and stops feeding the billboard from props", () => {
    render(<AutoMessageBillboardTest />);

    fireEvent.click(screen.getByRole("button", { name: "SignalR Mode" }));
    expect(screen.getByText(/Текущий режим: signalr/)).toBeTruthy();
    expect(billboardMessages()).toBe("undefined");

    fireEvent.click(screen.getByRole("button", { name: "Storybook Mode" }));
    expect(screen.getByText(/Текущий режим: storybook/)).toBeTruthy();
    expect(billboardMessages()).toContain("Привет всем! Как дела?");
  });

  it("simulate SignalR appends every 5s and stops after 30s", () => {
    vi.useFakeTimers();
    render(<AutoMessageBillboardTest />);

    fireEvent.click(
      screen.getByRole("button", { name: "Симулировать SignalR" })
    );
    expect(screen.getByText(/Сообщений в очереди: 5/)).toBeTruthy();

    act(() => vi.advanceTimersByTime(5000));
    expect(screen.getByText(/Сообщений в очереди: 6/)).toBeTruthy();
    expect(billboardMessages()).toContain("SignalR сообщение");

    act(() => vi.advanceTimersByTime(5000));
    expect(screen.getByText(/Сообщений в очереди: 7/)).toBeTruthy();

    const queueCount = () =>
      Number(
        screen.getByText(/Сообщений в очереди:/).textContent?.match(/\d+/)?.[0]
      );
    for (let index = 0; index < 4; index += 1) {
      act(() => vi.advanceTimersByTime(5000));
    }
    const settledCount = queueCount();
    expect(settledCount).toBeGreaterThanOrEqual(10);

    // Interval was cleared at 30s: further time adds nothing.
    act(() => vi.advanceTimersByTime(30_000));
    expect(queueCount()).toBe(settledCount);
  });
});
