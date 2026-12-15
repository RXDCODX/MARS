import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const commands = vi.hoisted(() => ({
  value: [] as Array<{ command: string; description: string }>,
}));

vi.mock("../../hooks/useSoundRequestCommands", () => ({
  useSoundRequestCommands: () => commands.value,
}));

import { CommandCarousel } from "./CommandCarousel";

function shownCommand(): string {
  return screen.getByText(/^!/).textContent ?? "";
}

function slideClass(): string {
  return screen.getByText(/^!/).parentElement?.className ?? "";
}

beforeEach(() => {
  vi.useFakeTimers();
  commands.value = [];
});

afterEach(() => {
  vi.useRealTimers();
});

describe("CommandCarousel", () => {
  it("shows the fallback commands when the API returns none", () => {
    render(<CommandCarousel />);

    expect(shownCommand()).toBe("!sr");
    expect(screen.getByText("Добавить трек в очередь")).toBeTruthy();
  });

  it("walks entering -> displaying -> exiting -> next command on the interval", () => {
    render(<CommandCarousel />);
    expect(slideClass()).toContain("entering");

    act(() => vi.advanceTimersByTime(600));
    expect(slideClass()).toContain("displaying");
    expect(shownCommand()).toBe("!sr");

    act(() => vi.advanceTimersByTime(6999));
    expect(slideClass()).toContain("displaying");

    // At 7600ms the exit timer and the next-command timer fire together.
    act(() => vi.advanceTimersByTime(1));
    expect(shownCommand()).toBe("!srwrong");
    expect(screen.getByText("Отменить последний заказанный трек")).toBeTruthy();
    expect(slideClass()).toContain("entering");
  });

  it("cycles through all fallback commands and wraps around", () => {
    render(<CommandCarousel />);

    const seen: string[] = [];
    for (let index = 0; index < 5; index += 1) {
      seen.push(shownCommand());
      act(() => vi.advanceTimersByTime(7600));
    }

    expect(seen).toEqual(["!sr", "!srwrong", "!song", "!queue", "!sr"]);
  });

  it("uses API commands when available", () => {
    commands.value = [
      { command: "!custom1", description: "Первая своя" },
      { command: "!custom2", description: "Вторая своя" },
    ];
    render(<CommandCarousel />);

    expect(shownCommand()).toBe("!custom1");
    expect(screen.getByText("Первая своя")).toBeTruthy();

    act(() => vi.advanceTimersByTime(7600));
    expect(shownCommand()).toBe("!custom2");

    act(() => vi.advanceTimersByTime(7600));
    expect(shownCommand()).toBe("!custom1");
  });

  it("keeps a single API command on screen", () => {
    commands.value = [{ command: "!only", description: "Единственная" }];
    render(<CommandCarousel />);

    act(() => vi.advanceTimersByTime(7600 * 2));
    expect(shownCommand()).toBe("!only");
  });

  it("applies the compact size class when compact is set", () => {
    const { container, rerender } = render(<CommandCarousel />);
    expect(container.firstElementChild?.className).toContain("full");

    rerender(<CommandCarousel compact />);
    expect(container.firstElementChild?.className).toContain("compact");
  });

  it("stops cycling after unmount", () => {
    const { unmount } = render(<CommandCarousel />);
    unmount();

    expect(() => act(() => vi.advanceTimersByTime(30_000))).not.toThrow();
  });
});
