/* eslint-disable unicorn/filename-case -- имя файла повторяет PascalCase-компонент */
import { act, cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { TwitchUser } from "@/shared/api";
import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";

import AllRefund from "./AllRefund";

const user = {
  twitchId: "1001",
  userLogin: "viewer",
  displayName: "Pyro",
  profileImageUrl: "https://example.test/pyro.png",
  chatColor: "#ff7f50",
} as unknown as TwitchUser;

describe("AllRefund", () => {
  let adapter: FakeHubAdapter;

  beforeEach(async () => {
    vi.useFakeTimers();
    vi.spyOn(HTMLMediaElement.prototype, "play").mockResolvedValue(undefined);
    vi.spyOn(HTMLMediaElement.prototype, "pause").mockImplementation(() => {});

    adapter = new FakeHubAdapter();
    // start() сам поднимает обработчики шины и открывает поддельное соединение.
    await useOverlayHubStore.getState().start(adapter);
  });

  afterEach(() => {
    // Сначала размонтируем: cleanup компонента вызывает UnmuteSessions, и
    // сбрасывать соединение до этого нельзя.
    cleanup();
    vi.useRealTimers();
    vi.restoreAllMocks();
    useOverlayHubStore.getState().reset();
  });

  it("показывает вступление, таймер и пользователя", () => {
    render(<AllRefund user={user} onComplete={vi.fn()} />);

    expect(screen.getByTestId("all-refund-content")).toBeTruthy();
    expect(screen.getByTestId("text-timer-caption")).toHaveTextContent(
      "Возврат баллов канала"
    );
    // 72 секунды в формате mm:ss.
    expect(screen.getByTestId("text-timer-value")).toHaveTextContent("01:12");
    expect(screen.getByTestId("text-hero-line")).toHaveTextContent(
      "Алармагеддон"
    );
    expect(screen.getByTestId("text-user-name")).toHaveTextContent("Pyro");
    expect(screen.getByAltText("Pyro")).toHaveAttribute(
      "src",
      "https://example.test/pyro.png"
    );
  });

  it("отсчитывает время", () => {
    render(<AllRefund user={user} onComplete={vi.fn()} />);

    act(() => {
      vi.advanceTimersByTime(1000);
    });

    expect(screen.getByTestId("text-timer-value")).toHaveTextContent("01:11");
  });

  it("завершается по истечении 72 секунд ровно один раз", () => {
    const onComplete = vi.fn();
    render(<AllRefund user={user} onComplete={onComplete} />);

    act(() => {
      vi.advanceTimersByTime(71_000);
    });
    expect(onComplete).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1000);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);

    act(() => {
      vi.advanceTimersByTime(5000);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it("глушит звук на время возврата и возвращает его после", () => {
    const { unmount } = render(<AllRefund user={user} onComplete={vi.fn()} />);

    expect(adapter.sent.some(call => call.method === "MuteAll")).toBe(true);

    unmount();

    expect(adapter.sent.some(call => call.method === "UnmuteSessions")).toBe(
      true
    );
  });

  it("показывает инициал, если аватара нет", () => {
    render(
      <AllRefund
        user={{ ...user, profileImageUrl: undefined } as TwitchUser}
        onComplete={vi.fn()}
      />
    );

    expect(screen.queryByAltText("Pyro")).not.toBeInTheDocument();
    expect(screen.getByText("P")).toBeTruthy();
  });
});
