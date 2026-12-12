/* eslint-disable unicorn/filename-case, unicorn/no-null -- имя файла повторяет компонент; setOverlayAdapter принимает null */
import { act, fireEvent, render, screen } from "@testing-library/react";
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

import { FumoFriday } from "./FumoFriday";

const video = () => screen.getByTestId("fumo-cirno").querySelector("video");

describe("FumoFriday", () => {
  let adapter: FakeHubAdapter;

  beforeEach(() => {
    vi.useFakeTimers();
    adapter = new FakeHubAdapter();
    adapter.connect(buildOverlayBusHandlers());
    setOverlayAdapter(adapter);
  });

  afterEach(() => {
    vi.useRealTimers();
    setOverlayAdapter(null);
    document.title = "";
  });

  it("ставит заголовок документа", () => {
    render(<FumoFriday />);

    expect(document.title).toBe("FumoFriday");
    expect(screen.queryByTestId("fumo-cirno")).not.toBeInTheDocument();
  });

  it("поздравляет зрителя из события", () => {
    render(<FumoFriday />);

    act(() =>
      adapter.emit("FumoFriday", {
        user: { displayName: "MikuFan", chatColor: "#00ff00" },
      })
    );

    expect(screen.getByTestId("fumo-cirno")).toBeTruthy();
    expect(screen.getByText("MikuFan!")).toBeTruthy();
    expect(screen.getByText("HAPPY FUMO FRIDAY!")).toBeTruthy();
  });

  it("убирает поздравление после видео и задержки", () => {
    render(<FumoFriday />);
    act(() =>
      adapter.emit("FumoFriday", {
        user: { displayName: "MikuFan", chatColor: "#00ff00" },
      })
    );

    act(() => {
      fireEvent.ended(video()!);
    });
    act(() => {
      vi.advanceTimersByTime(1400);
    });
    expect(screen.getByTestId("fumo-cirno")).toBeTruthy();

    act(() => {
      vi.advanceTimersByTime(100);
    });
    expect(screen.queryByTestId("fumo-cirno")).not.toBeInTheDocument();
  });

  it("подставляет пустое имя, если в событии нет пользователя", () => {
    render(<FumoFriday />);

    act(() => adapter.emit("FumoFriday", {}));

    expect(screen.getByTestId("fumo-cirno")).toBeTruthy();
    expect(screen.getByText("!")).toBeTruthy();
  });
});
