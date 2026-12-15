import { fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: ReactNode }) => <div>{children}</div>,
}));

import { Reimu } from "./Reimu";

describe("Reimu", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("рендерит поздравление и по ended видео зовёт callback через 1.5с", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    const { container } = render(
      <Reimu
        displayName={{ message: "Pyro", color: "#ff0000" } as never}
        callback={callback}
      />
    );
    expect(screen.getByTestId("fumo-reimu")).toBeTruthy();
    expect(screen.getByText("Pyro")).toBeTruthy();
    expect(screen.getByText("HAPPY FUMO FRIDAY!")).toBeTruthy();

    const video = container.querySelector("video") as HTMLVideoElement;
    fireEvent.ended(video);
    expect(callback).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1500);
    expect(callback).toHaveBeenCalledTimes(1);
  });
});
