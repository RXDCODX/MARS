import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const captured = vi.hoisted(() => ({
  handlers: {} as Record<string, (payload: unknown) => void>,
}));

vi.mock("@/shared/api/realtime/useOverlayEvent", () => ({
  useOverlayEvent: (name: string, handler: (payload: unknown) => void) => {
    captured.handlers[name] = handler;
  },
}));

vi.mock("./Confetty", () => ({
  Confettyv2: ({ callback }: { callback: () => void }) => (
    <button type="button" onClick={callback}>
      confetty-done
    </button>
  ),
}));

vi.mock("./Firework", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <button type="button" onClick={callback}>
      firework-done
    </button>
  ),
}));

vi.mock("./EmojiParticles", () => ({
  default: ({ input, callback }: { input: string; callback?: () => void }) => (
    <button type="button" onClick={callback}>
      emoji:{input}
    </button>
  ),
}));

import Manager from "./Manager";

describe("ScreenParticles Manager", () => {
  beforeEach(() => {
    captured.handlers = {};
  });

  it("создаёт конфетти по событию и убирает по callback", () => {
    render(<Manager />);
    act(() =>
      captured.handlers.MakeScreenParticles?.({ particles: "Confetty" })
    );
    expect(screen.getByText("confetty-done")).toBeTruthy();

    fireEvent.click(screen.getByText("confetty-done"));
    expect(screen.queryByText("confetty-done")).toBeNull();
  });

  it("создаёт фейерверк по событию", () => {
    render(<Manager />);
    act(() =>
      captured.handlers.MakeScreenParticles?.({ particles: "Fireworks" })
    );
    expect(screen.getByText("firework-done")).toBeTruthy();
  });

  it("игнорирует события без нужных полей", () => {
    render(<Manager />);
    act(() => captured.handlers.MakeScreenParticles?.({}));
    act(() => captured.handlers.MakeScreenEmojisParticles?.({}));
    expect(screen.queryByText("confetty-done")).toBeNull();
    expect(screen.queryByText(/emoji:/)).toBeNull();
  });

  it("создаёт emoji-частицы по сообщению и убирает по callback", () => {
    render(<Manager />);
    act(() =>
      captured.handlers.MakeScreenEmojisParticles?.({ message: "hello" })
    );
    expect(screen.getByText("emoji:hello")).toBeTruthy();

    fireEvent.click(screen.getByText("emoji:hello"));
    expect(screen.queryByText("emoji:hello")).toBeNull();
  });
});
