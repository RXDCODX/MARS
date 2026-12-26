import type { Decorator, Meta, StoryObj } from "@storybook/react-vite";
import { useState, type CSSProperties } from "react";
import { expect, userEvent, within } from "storybook/test";

import { waitFor } from "@/overlays/__storybook__/waitFor";

import { PredictionsView } from "./Predictions";
import { playPredictionCue } from "./sound";
import type {
  PredictionCue,
  PredictionOutcome,
  PredictionState,
} from "./types";
import type { PredictionOverlayView } from "./usePredictionOverlay";

function outcome(
  id: string,
  title: string,
  channelPoints: number,
  color = "blue"
): PredictionOutcome {
  return { id, title, channelPoints, color };
}

interface ViewOptions {
  title?: string;
  display?: PredictionOverlayView["display"];
  secondsRemaining?: number | null;
  winnerOutcomeId?: string | null;
  outcomes: PredictionOutcome[];
}

function makeView(options: ViewOptions): PredictionOverlayView {
  const {
    title = "Кто победит?",
    display = "active",
    secondsRemaining = 42,
    winnerOutcomeId = null,
    outcomes,
  } = options;
  const phase: PredictionState["phase"] =
    display === "result"
      ? "resolved"
      : display === "locked"
        ? "locked"
        : "active";
  const prediction: PredictionState = {
    id: "story-prediction",
    title,
    phase,
    startedAt: "2026-12-26T12:00:00.000Z",
    locksAt: display === "active" ? "2026-12-26T12:01:00.000Z" : null,
    endedAt: display === "result" ? "2026-12-26T12:02:00.000Z" : null,
    winningOutcomeId: display === "result" ? winnerOutcomeId : null,
    outcomes,
  };

  return {
    prediction,
    display,
    secondsRemaining: display === "active" ? secondsRemaining : null,
    winnerOutcomeId: display === "result" ? winnerOutcomeId : null,
  };
}

const twoOutcomesEven = makeView({
  title: "Кто победит в матче?",
  secondsRemaining: 42,
  outcomes: [
    outcome("yes", "Да", 500, "blue"),
    outcome("no", "Нет", 500, "pink"),
  ],
});

const twoOutcomesUnequal = makeView({
  title: "Успеет ли стример закончить марафон?",
  secondsRemaining: 128,
  outcomes: [
    outcome("yes", "Да, стрим пройдёт по плану", 1200, "blue"),
    outcome("no", "Нет, всё сломается", 300, "pink"),
  ],
});

const zeroBets = makeView({
  title: "Нулевые ставки: делим поровну",
  secondsRemaining: 60,
  outcomes: [outcome("yes", "Да", 0, "blue"), outcome("no", "Нет", 0, "pink")],
});

const fiveOutcomes = makeView({
  title: "Какой фильм смотрим в пятницу?",
  secondsRemaining: 95,
  outcomes: [
    outcome("a", "Интерстеллар", 600, "blue"),
    outcome("b", "Дюна", 250, "pink"),
    outcome("c", "Марсианин", 100, "blue"),
    outcome("d", "Гравитация", 45, "pink"),
    outcome("e", "Солярис", 0, "blue"),
  ],
});

const tenOutcomes = makeView({
  title: "Десять вариантов развития стрима",
  secondsRemaining: 75,
  outcomes: Array.from({ length: 10 }, (_, index) =>
    outcome(
      `o${index + 1}`,
      index === 1
        ? "Очень длинное название варианта, которое должно обрезаться в легенде"
        : `Вариант ${index + 1}`,
      [1200, 900, 700, 500, 350, 200, 120, 60, 10, 0][index] ?? 0,
      index % 2 === 0 ? "blue" : "pink"
    )
  ),
});

const lockedView = makeView({
  title: "Ставки закрыты: кто победит?",
  display: "locked",
  outcomes: twoOutcomesUnequal.prediction.outcomes,
});

const winnerResult = makeView({
  title: "Кто победит в матче?",
  display: "result",
  winnerOutcomeId: "yes",
  outcomes: [
    outcome("yes", "Да", 800, "blue"),
    outcome("no", "Нет", 200, "pink"),
  ],
});

const multiWinnerResult = makeView({
  title: "Какой фильм смотрим в пятницу?",
  display: "result",
  winnerOutcomeId: "b",
  outcomes: fiveOutcomes.prediction.outcomes,
});

const longText = makeView({
  title:
    "Очень длинный заголовок прогноза, который занимает больше двух строк и должен обрезаться ровно после второй",
  secondsRemaining: 17,
  outcomes: [
    outcome(
      "yes",
      "Очень длинное название первого исхода, которое не помещается в строку",
      700,
      "blue"
    ),
    outcome(
      "no",
      "Ещё одно очень длинное название второго исхода, которое тоже обрезается",
      300,
      "pink"
    ),
  ],
});

const checkerboardStyle: CSSProperties = {
  backgroundColor: "#111827",
  backgroundImage:
    "linear-gradient(45deg, #1f2937 25%, transparent 25%, transparent 75%, #1f2937 75%), linear-gradient(45deg, #1f2937 25%, transparent 25%, transparent 75%, #1f2937 75%)",
  backgroundPosition: "0 0, 20px 20px",
  backgroundSize: "40px 40px",
};

function frame(width: number, height: number): Decorator {
  return Story => (
    <div
      style={{
        ...checkerboardStyle,
        position: "relative",
        width,
        height,
        overflow: "hidden",
        transform: "translateZ(0)",
      }}
    >
      <Story />
    </div>
  );
}

function text(canvasElement: HTMLElement, testId: string): string {
  return (
    canvasElement.querySelector(`[data-testid="${testId}"]`)?.textContent ?? ""
  );
}

function element(canvasElement: HTMLElement, testId: string): HTMLElement {
  const node = canvasElement.querySelector(`[data-testid="${testId}"]`);

  if (!(node instanceof HTMLElement)) {
    throw new Error(`Не найден элемент ${testId}`);
  }

  return node;
}

const SOUND_CUES: { cue: PredictionCue; label: string }[] = [
  { cue: "start", label: "Старт" },
  { cue: "lock", label: "Закрыто" },
  { cue: "win", label: "Победитель" },
  { cue: "cancel", label: "Отмена" },
];

const soundLabel = (cue: PredictionCue): string =>
  SOUND_CUES.find(item => item.cue === cue)?.label ?? cue;

/** Демо звуков: каждый сигнал запускается только по нажатию кнопки. */
function SoundDemoPanel() {
  const [lastCue, setLastCue] = useState<PredictionCue | null>(null);

  const trigger = (cue: PredictionCue) => {
    playPredictionCue(cue);
    setLastCue(cue);
  };

  return (
    <div
      data-testid="prediction-sound-demo"
      style={{
        boxSizing: "border-box",
        padding: 24,
        color: "#fff",
        fontFamily: "system-ui, sans-serif",
      }}
    >
      <h2 style={{ margin: "0 0 8px", fontSize: 20 }}>Звуки предсказаний</h2>
      <p style={{ margin: "0 0 16px", opacity: 0.8 }}>
        Автозапуска нет: звук проигрывается только после нажатия на кнопку.
      </p>
      <div style={{ display: "flex", flexWrap: "wrap", gap: 8 }}>
        {SOUND_CUES.map(({ cue, label }) => (
          <button
            key={cue}
            type="button"
            data-testid={`prediction-sound-${cue}`}
            onClick={() => trigger(cue)}
            style={{
              padding: "8px 14px",
              border: "1px solid rgb(255 255 255 / 35%)",
              borderRadius: 8,
              background: "rgb(17 24 39 / 90%)",
              color: "#fff",
              fontSize: 14,
              cursor: "pointer",
            }}
          >
            {label}
          </button>
        ))}
      </div>
      <p
        data-testid="prediction-sound-status"
        style={{ margin: "16px 0 0", opacity: 0.9 }}
      >
        {lastCue === null
          ? "Звук ещё не запускался"
          : `Последний сигнал: ${soundLabel(lastCue)}`}
      </p>
    </div>
  );
}

const meta: Meta<typeof PredictionsView> = {
  title: "OBS Components/Predictions",
  component: PredictionsView,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Оверлей предсказаний Twitch поверх прозрачного фона: заголовок, исходы, баллы, таймер/закрытие/победитель и полоса долей. Масштабируется через container queries от базовой ширины 960 px; в приложении данные приходят из usePredictionOverlay.",
      },
    },
  },
  decorators: [frame(960, 420)],
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const TwoOutcomesEven: Story = {
  args: { view: twoOutcomesEven },
  play: async ({ canvasElement }) => {
    const root = element(canvasElement, "obs-predictions");
    expect(root.getAttribute("data-layout")).toBe("pair");
    expect(text(canvasElement, "predictions-title")).toBe(
      "Кто победит в матче?"
    );
    expect(text(canvasElement, "predictions-timer")).toBe("00:42");
    expect(text(canvasElement, "prediction-points-yes")).toBe("500");
    expect(text(canvasElement, "prediction-points-no")).toBe("500");
    expect(text(canvasElement, "prediction-bar-percent-yes")).toBe("50%");
    expect(text(canvasElement, "prediction-bar-percent-no")).toBe("50%");
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
  },
};

export const TwoOutcomesUnequal: Story = {
  args: { view: twoOutcomesUnequal },
  play: async ({ canvasElement }) => {
    expect(text(canvasElement, "predictions-timer")).toBe("02:08");
    expect(text(canvasElement, "prediction-points-yes")).toBe("1.2K");
    expect(text(canvasElement, "prediction-points-no")).toBe("300");
    expect(text(canvasElement, "prediction-bar-percent-yes")).toBe("80%");
    expect(text(canvasElement, "prediction-bar-percent-no")).toBe("20%");
  },
};

export const ZeroBets: Story = {
  args: { view: zeroBets },
  play: async ({ canvasElement }) => {
    expect(text(canvasElement, "prediction-points-yes")).toBe("0");
    expect(text(canvasElement, "prediction-points-no")).toBe("0");
    expect(text(canvasElement, "prediction-bar-percent-yes")).toBe("50%");
    expect(text(canvasElement, "prediction-bar-percent-no")).toBe("50%");
    expect(
      element(canvasElement, "prediction-segment-yes").style.flexGrow
    ).toBe("50");
    expect(element(canvasElement, "prediction-segment-no").style.flexGrow).toBe(
      "50"
    );
  },
};

export const FiveOutcomes: Story = {
  args: { view: fiveOutcomes },
  play: async ({ canvasElement }) => {
    const root = element(canvasElement, "obs-predictions");
    expect(root.getAttribute("data-layout")).toBe("multi");
    const legend = element(canvasElement, "predictions-legend");
    expect(legend.className).not.toContain("legendWrapped");
    expect(
      canvasElement.querySelectorAll('[data-testid^="prediction-legend-"]')
    ).toHaveLength(5);
    expect(
      canvasElement.querySelectorAll('[data-testid^="prediction-segment-"]')
    ).toHaveLength(4);
    expect(text(canvasElement, "prediction-bar-percent-c")).toBe("10%");
    expect(text(canvasElement, "prediction-fallback-percent-d")).toBe("5%");
    expect(text(canvasElement, "prediction-fallback-percent-e")).toBe("0%");
    expect(
      canvasElement.querySelector('[data-testid="prediction-segment-e"]')
    ).toBeNull();
    expect(text(canvasElement, "predictions-timer")).toBe("01:35");
  },
};

export const TenOutcomes: Story = {
  args: { view: tenOutcomes },
  play: async ({ canvasElement }) => {
    const root = element(canvasElement, "obs-predictions");
    const legend = element(canvasElement, "predictions-legend");
    expect(legend.className).toContain("legendWrapped");
    expect(legend.style.gridTemplateColumns).toContain("repeat(5");
    expect(
      canvasElement.querySelectorAll('[data-testid^="prediction-legend-"]')
    ).toHaveLength(10);
    expect(
      canvasElement.querySelectorAll('[data-testid^="prediction-segment-"]')
    ).toHaveLength(9);
    expect(text(canvasElement, "prediction-fallback-percent-o9")).toBe("<1%");
    expect(text(canvasElement, "prediction-fallback-percent-o10")).toBe("0%");
    expect(
      canvasElement.querySelector('[data-testid="prediction-segment-o10"]')
    ).toBeNull();
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
  },
};

export const Locked: Story = {
  args: { view: lockedView },
  play: async ({ canvasElement }) => {
    expect(text(canvasElement, "predictions-timer")).toBe("Закрыто");
    expect(
      canvasElement.querySelector('[data-testid="predictions-result"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="prediction-segment-yes"]')
    ).not.toBeNull();
    expect(text(canvasElement, "prediction-points-yes")).toBe("1.2K");
  },
};

export const WinnerResult: Story = {
  args: { view: winnerResult },
  play: async ({ canvasElement }) => {
    expect(text(canvasElement, "predictions-result")).toBe("Победил: Да — 80%");
    expect(
      element(canvasElement, "prediction-segment-yes").getAttribute(
        "data-winner"
      )
    ).toBe("true");
    expect(
      element(canvasElement, "prediction-segment-no").getAttribute(
        "data-dimmed"
      )
    ).toBe("true");

    const winner = element(canvasElement, "prediction-segment-yes");
    const loser = element(canvasElement, "prediction-segment-no");

    await waitFor(
      () =>
        Number(getComputedStyle(loser).opacity) < 0.5 &&
        Number(getComputedStyle(winner).opacity) > 0.8
    );
    expect(Number(getComputedStyle(winner).opacity)).toBeGreaterThan(0.8);
    expect(Number(getComputedStyle(loser).opacity)).toBeLessThan(0.5);
  },
};

export const MultiWinnerResult: Story = {
  args: { view: multiWinnerResult },
  play: async ({ canvasElement }) => {
    expect(text(canvasElement, "predictions-result")).toBe(
      "Победил: Дюна — 25%"
    );
    expect(
      element(canvasElement, "prediction-legend-b").getAttribute("data-winner")
    ).toBe("true");
    expect(
      element(canvasElement, "prediction-legend-a").getAttribute("data-dimmed")
    ).toBe("true");
    expect(
      element(canvasElement, "prediction-segment-b").getAttribute("data-winner")
    ).toBe("true");
  },
};

export const LongText: Story = {
  args: { view: longText },
  play: async ({ canvasElement }) => {
    const title = element(canvasElement, "predictions-title");
    expect(title.textContent).toBe(
      "Очень длинный заголовок прогноза, который занимает больше двух строк и должен обрезаться ровно после второй"
    );
    const style = getComputedStyle(title);
    expect(style.webkitLineClamp).toBe("2");
    const name = within(canvasElement).getByText(
      "Очень длинное название первого исхода, которое не помещается в строку"
    );
    expect(name.scrollWidth).toBeGreaterThan(name.clientWidth);
    const root = element(canvasElement, "obs-predictions");
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
  },
};

export const Narrow420: Story = {
  args: { view: tenOutcomes },
  decorators: [frame(420, 320)],
  play: async ({ canvasElement }) => {
    const root = element(canvasElement, "obs-predictions");
    const frameElement = root.parentElement;

    expect(root.getBoundingClientRect().width).toBeCloseTo(420, 0);
    if (frameElement !== null) {
      const rootRect = root.getBoundingClientRect();
      const frameRect = frameElement.getBoundingClientRect();
      expect(rootRect.left).toBeGreaterThanOrEqual(frameRect.left - 1);
      expect(rootRect.right).toBeLessThanOrEqual(frameRect.right + 1);
    }
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
    expect(text(canvasElement, "predictions-timer")).toBe("01:15");
    expect(element(canvasElement, "predictions-legend").className).toContain(
      "legendWrapped"
    );
  },
};

export const Base960: Story = {
  args: { view: fiveOutcomes },
  decorators: [frame(960, 420)],
  play: async ({ canvasElement }) => {
    const root = element(canvasElement, "obs-predictions");
    expect(root.getBoundingClientRect().width).toBeCloseTo(960, 0);
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
    expect(
      canvasElement.querySelectorAll('[data-testid^="prediction-legend-"]')
    ).toHaveLength(5);
    expect(text(canvasElement, "predictions-timer")).toBe("01:35");
  },
};

export const SoundDemo: Story = {
  render: () => <SoundDemoPanel />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const status = canvas.getByTestId("prediction-sound-status");
    expect(status.textContent).toBe("Звук ещё не запускался");

    await userEvent.click(canvas.getByTestId("prediction-sound-start"));
    await waitFor(() =>
      status.textContent?.includes("Последний сигнал: Старт")
    );

    await userEvent.click(canvas.getByTestId("prediction-sound-lock"));
    await waitFor(() =>
      status.textContent?.includes("Последний сигнал: Закрыто")
    );

    await userEvent.click(canvas.getByTestId("prediction-sound-win"));
    await waitFor(() =>
      status.textContent?.includes("Последний сигнал: Победитель")
    );

    await userEvent.click(canvas.getByTestId("prediction-sound-cancel"));
    await waitFor(() =>
      status.textContent?.includes("Последний сигнал: Отмена")
    );
  },
};
