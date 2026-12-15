import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const data = vi.hoisted(() => ({
  value: [] as unknown,
}));

vi.mock("./imageAssets", () => ({
  getDataPath: () => data.value,
  getImagePath: () => "duolingo.webp",
}));

import { Quiz } from "./Quiz";

const questions = [
  { text: "Первый вопрос?", choices: ["А", "Б", "В", "Г"], answer: 1 },
  {
    text: "Второй вопрос?",
    choices: ["Раз", "Два", "Три", "Четыре"],
    answer: 0,
  },
];

function renderQuiz() {
  render(<Quiz />);
  // Shuffle uses Math.random; question text order is not asserted here.
  return screen.getByTestId("adhd-quiz");
}

describe("Quiz", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.spyOn(Math, "random").mockReturnValue(0);
    data.value = questions;
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("renders a question with choices and the 30s timer", () => {
    renderQuiz();

    expect(screen.getByText(/вопрос\?$/)).toBeTruthy();
    expect(screen.getByAltText("Duolingo Owl")).toBeTruthy();
    expect(screen.getAllByRole("button")).toHaveLength(4);
    expect(screen.getByText("30")).toBeTruthy();

    act(() => vi.advanceTimersByTime(1000));
    expect(screen.getByText("29")).toBeTruthy();
    for (let index = 0; index < 2; index += 1) {
      act(() => vi.advanceTimersByTime(1000));
    }
    expect(screen.getByText("27")).toBeTruthy();
  });

  it("selecting an answer shows the result, disables choices, then advances after 3s", () => {
    renderQuiz();
    const firstText = screen.getByText(/вопрос\?$/).textContent;
    const buttons = screen.getAllByRole("button");
    expect(buttons).toHaveLength(4);

    act(() => fireEvent.click(buttons[0]!));

    expect(
      buttons.every(button => (button as HTMLButtonElement).disabled)
    ).toBe(true);
    // Second click is ignored while the result is shown.
    act(() => fireEvent.click(buttons[1]!));
    expect(screen.getByText(/вопрос\?$/).textContent).toBe(firstText);

    act(() => vi.advanceTimersByTime(3000));
    expect(screen.getByText(/вопрос\?$/).textContent).not.toBe(firstText);
    expect(screen.getByText("30")).toBeTruthy();
    expect(
      screen
        .getAllByRole("button")
        .every(button => !(button as HTMLButtonElement).disabled)
    ).toBe(true);
  });

  it("on timeout shows the answer state and moves on after 3s", () => {
    renderQuiz();
    const firstText = screen.getByText(/вопрос\?$/).textContent;

    for (let index = 0; index < 30; index += 1) {
      act(() => vi.advanceTimersByTime(1000));
    }
    expect(screen.getByText("0")).toBeTruthy();
    expect(
      screen
        .getAllByRole("button")
        .every(button => (button as HTMLButtonElement).disabled)
    ).toBe(true);

    act(() => vi.advanceTimersByTime(3000));
    expect(screen.getByText(/вопрос\?$/).textContent).not.toBe(firstText);
    expect(screen.getByText("30")).toBeTruthy();
  });

  it("wraps back to the first question after the last one", () => {
    renderQuiz();

    for (let index = 0; index < 2; index += 1) {
      act(() => fireEvent.click(screen.getAllByRole("button")[0]!));
      act(() => vi.advanceTimersByTime(3000));
    }

    expect(screen.getByTestId("adhd-quiz")).toBeTruthy();
    expect(screen.getByText(/вопрос\?$/)).toBeTruthy();
    expect(screen.getByText("30")).toBeTruthy();
  });

  it("renders nothing when the data source is not an array", () => {
    data.value = "owl.txt";
    const { container } = render(<Quiz />);

    expect(container.querySelector("[data-testid='adhd-quiz']")).toBeNull();
  });

  it("clears its timer on unmount", () => {
    const { unmount } = render(<Quiz />);
    unmount();

    expect(() => act(() => vi.advanceTimersByTime(5000))).not.toThrow();
  });
});
