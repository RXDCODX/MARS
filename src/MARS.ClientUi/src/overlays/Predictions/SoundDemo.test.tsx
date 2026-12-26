import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

const soundMocks = vi.hoisted(() => ({
  playPredictionCue: vi.fn(),
}));

vi.mock("./sound", () => ({
  playPredictionCue: soundMocks.playPredictionCue,
}));

import SoundDemo from "./SoundDemo";

describe("SoundDemo", () => {
  beforeEach(() => {
    soundMocks.playPredictionCue.mockReset();
  });

  it("mounts with four labelled buttons and does not play any cue", () => {
    render(<SoundDemo />);

    expect(soundMocks.playPredictionCue).not.toHaveBeenCalled();
    expect(
      screen.getAllByRole("button").map(button => button.textContent)
    ).toEqual(["Старт", "Закрыто", "Победитель", "Отмена"]);
    expect(screen.getByTestId("prediction-sound-status")).toHaveTextContent(
      "Звук ещё не запускался"
    );
  });

  it("plays and reports each cue only after its button is clicked", async () => {
    const user = userEvent.setup();
    render(<SoundDemo />);

    const cues = [
      ["prediction-sound-start", "Старт", "start"],
      ["prediction-sound-lock", "Закрыто", "lock"],
      ["prediction-sound-win", "Победитель", "win"],
      ["prediction-sound-cancel", "Отмена", "cancel"],
    ] as const;

    for (const [testId, label, cue] of cues) {
      await user.click(screen.getByTestId(testId));

      expect(soundMocks.playPredictionCue).toHaveBeenLastCalledWith(cue);
      expect(screen.getByTestId("prediction-sound-status")).toHaveTextContent(
        `Последний сигнал: ${label}`
      );
    }

    expect(soundMocks.playPredictionCue.mock.calls).toEqual([
      ["start"],
      ["lock"],
      ["win"],
      ["cancel"],
    ]);
  });
});
