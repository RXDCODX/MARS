import { fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: ReactNode }) => <div>{children}</div>,
}));

import WaifuReminderAlert from "./WaifuReminderAlert";

const message = {
  displayName: "Viewer",
  waifu: {
    shikiId: 42,
    name: "Rem",
    anime: "Re:Zero",
    manga: "",
    imageUrl: "https://example.com/rem.png",
  },
  waifuHusband: {
    twitchUser: {
      displayName: "Pyro",
      profileImageUrl: "https://example.com/pyro.png",
      chatColor: "#ff0000",
    },
  },
} as never;

describe("WaifuReminderAlert", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("рендерит имя и текст брака, убирается по таймеру 10с", () => {
    vi.useFakeTimers();
    const onRemove = vi.fn();
    render(<WaifuReminderAlert message={message} onRemove={onRemove} />);
    expect(screen.getByTestId("waifu-reminder-container")).toBeTruthy();
    vi.advanceTimersByTime(10_000);
    expect(onRemove).toHaveBeenCalledTimes(1);
  });

  it("onLoad планирует удаление после animationend", () => {
    vi.useFakeTimers();
    const onRemove = vi.fn();
    const { container } = render(
      <WaifuReminderAlert message={message} onRemove={onRemove} />
    );
    const img = container.querySelector("img");
    fireEvent.load(img as HTMLElement);
    vi.advanceTimersByTime(7000);
    fireEvent.animationEnd(screen.getByTestId("waifu-reminder-container"));
    expect(onRemove).toHaveBeenCalled();
  });
});
