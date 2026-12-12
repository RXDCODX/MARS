/* eslint-disable unicorn/filename-case, unicorn/no-null -- имя файла повторяет компонент; twitchUser в DTO типизирован null */
import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { GaoAlertDto } from "@/shared/api";

import GaoAlert from "./GaoAlert";

/**
 * Оверлей Гао — чистый компонент по пропсам. Озвучка и картинка —
 * визуальные поверхности без доступных ролей, поэтому проверяются
 * `data-testid`-маркеры и атрибуты, которые видит пользователь.
 */
const textOnly = {
  id: "gao-1",
  isJustText: true,
  justText: "Гао!",
  twitchUser: null,
} as unknown as GaoAlertDto;

const withUser = {
  id: "gao-2",
  isJustText: false,
  justText: "",
  twitchUser: {
    displayName: "Viewer",
    profileImageUrl: "https://example.test/avatar.png",
  },
} as unknown as GaoAlertDto;

describe("GaoAlert", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.spyOn(Math, "random").mockReturnValue(0.9);
    vi.spyOn(HTMLMediaElement.prototype, "play").mockResolvedValue(undefined);
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("показывает только текст для текстового алерта", () => {
    render(<GaoAlert dto={textOnly} onComplete={vi.fn()} />);

    expect(screen.getByTestId("gao-alert-content")).toBeTruthy();
    expect(screen.getByTestId("text-gao-username")).toHaveTextContent("Гао!");
    expect(screen.queryByAltText("avatar")).not.toBeInTheDocument();
    // Вариант "notgao" выбран замоканным Math.random.
    expect(screen.getByTestId("img-gao-overlay")).toHaveAttribute(
      "alt",
      "notgao"
    );
  });

  it("показывает аватар и имя зрителя", () => {
    render(<GaoAlert dto={withUser} onComplete={vi.fn()} />);

    expect(screen.getByAltText("avatar")).toHaveAttribute(
      "src",
      "https://example.test/avatar.png"
    );
    expect(screen.getByTestId("text-gao-username")).toHaveTextContent("Viewer");
  });

  it("завершается сам через 5 секунд", () => {
    const onComplete = vi.fn();
    render(<GaoAlert dto={textOnly} onComplete={onComplete} />);

    act(() => {
      vi.advanceTimersByTime(4999);
    });
    expect(onComplete).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it("завершается при ошибке озвучки", () => {
    const onComplete = vi.fn();
    render(<GaoAlert dto={textOnly} onComplete={onComplete} />);

    const audio = document.querySelector("audio")!;
    act(() => {
      fireEvent.error(audio);
    });

    expect(onComplete).toHaveBeenCalledTimes(1);
  });
});
