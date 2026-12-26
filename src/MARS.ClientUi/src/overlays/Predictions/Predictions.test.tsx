import { render, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const overlayHook = vi.hoisted(() => ({
  usePredictionOverlay: vi.fn(),
}));
const soundMocks = vi.hoisted(() => ({
  preloadPredictionCues: vi.fn(),
}));

vi.mock("./usePredictionOverlay", () => ({
  usePredictionOverlay: overlayHook.usePredictionOverlay,
}));
vi.mock("./sound", () => ({
  preloadPredictionCues: soundMocks.preloadPredictionCues,
}));

import Predictions, {
  canFitBarLabel,
  legendColumnCount,
  MULTI_OUTCOME_PALETTE,
  PAIR_BLUE,
  PAIR_PALETTE,
  PAIR_PINK,
  PredictionsView,
  resolveOutcomeColors,
  resolveTextColor,
} from "./Predictions";
import type { PredictionOverlayView } from "./predictionMachine";
import type { PredictionOutcome, PredictionState } from "./types";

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
  outcomes?: PredictionOutcome[];
}

function makeView(options: ViewOptions = {}): PredictionOverlayView {
  const {
    title = "Кто победит?",
    display = "active",
    secondsRemaining = 42,
    winnerOutcomeId = null,
    outcomes = [
      outcome("yes", "Да", 500, "blue"),
      outcome("no", "Нет", 500, "pink"),
    ],
  } = options;
  const phase: PredictionState["phase"] =
    display === "result"
      ? "resolved"
      : display === "locked"
        ? "locked"
        : "active";
  const prediction: PredictionState = {
    id: "pred-1",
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

function legendItems(canvasElement?: HTMLElement): Element[] {
  const scope = canvasElement ?? document.body;

  return [...scope.querySelectorAll('[data-testid^="prediction-legend-"]')];
}

describe("Predictions", () => {
  beforeEach(() => {
    overlayHook.usePredictionOverlay.mockReset();
    soundMocks.preloadPredictionCues.mockReset();
  });

  it("контейнер ничего не рендерит, пока хук возвращает null", () => {
    overlayHook.usePredictionOverlay.mockReturnValue(null);

    const { container } = render(<Predictions />);

    expect(container.firstChild).toBeNull();
    expect(screen.queryByTestId("obs-predictions")).toBeNull();
  });

  it("прогревает звуковые подсказки один раз при монтировании контейнера", () => {
    overlayHook.usePredictionOverlay.mockReturnValue(null);

    render(<Predictions />);

    expect(soundMocks.preloadPredictionCues).toHaveBeenCalledTimes(1);
  });

  it("чистый слой не прогревает звук при монтировании", () => {
    render(<PredictionsView view={makeView()} />);

    expect(soundMocks.preloadPredictionCues).not.toHaveBeenCalled();
  });

  it("контейнер рендерит view из хука", () => {
    overlayHook.usePredictionOverlay.mockReturnValue(
      makeView({ secondsRemaining: 7 })
    );

    render(<Predictions />);

    expect(screen.getByTestId("obs-predictions")).toHaveAttribute(
      "data-display",
      "active"
    );
    expect(screen.getByTestId("predictions-title")).toHaveTextContent(
      "Кто победит?"
    );
    expect(screen.getByTestId("predictions-timer")).toHaveTextContent("00:07");
  });

  it("2 исхода: парная раскладка с именами по краям, пилюлями и полосой", () => {
    render(
      <PredictionsView
        view={makeView({
          secondsRemaining: 42,
          outcomes: [
            outcome("yes", "Да", 500, "blue"),
            outcome("no", "Нет", 500, "pink"),
          ],
        })}
      />
    );

    const root = screen.getByTestId("obs-predictions");
    expect(root).toHaveAttribute("data-layout", "pair");
    expect(root).toHaveAttribute("data-display", "active");
    expect(root).toHaveAttribute("data-outcome-count", "2");
    expect(screen.getByTestId("predictions-timer")).toHaveTextContent("00:42");

    const yesLegend = screen.getByTestId("prediction-legend-yes");
    const noLegend = screen.getByTestId("prediction-legend-no");
    expect(yesLegend.className).toContain("pairOutcomeLeft");
    expect(noLegend.className).toContain("pairOutcomeRight");
    expect(within(yesLegend).getByText("Да").className).toContain("pairName");
    expect(within(noLegend).getByText("Нет").className).toContain("pairName");

    const yesPoints = screen.getByTestId("prediction-points-yes");
    const noPoints = screen.getByTestId("prediction-points-no");
    expect(yesPoints).toHaveTextContent("500");
    expect(noPoints).toHaveTextContent("500");
    expect(yesPoints.className).toContain("pointsPill");
    expect(yesPoints).toHaveStyle({ backgroundColor: PAIR_BLUE });
    expect(noPoints).toHaveStyle({ backgroundColor: PAIR_PINK });

    const yesSegment = screen.getByTestId("prediction-segment-yes");
    const noSegment = screen.getByTestId("prediction-segment-no");
    expect(yesSegment.className).toContain("segmentLeft");
    expect(noSegment.className).toContain("segmentRight");
    expect(yesSegment.firstElementChild?.className).toContain("segmentSurface");
    expect(noSegment.firstElementChild?.className).toContain("segmentSurface");
    expect(yesSegment.firstElementChild).toHaveStyle({
      backgroundColor: PAIR_BLUE,
    });
    expect(noSegment.firstElementChild).toHaveStyle({
      backgroundColor: PAIR_PINK,
    });
    expect(
      within(yesSegment).getByTestId("prediction-bar-percent-yes")
    ).toHaveTextContent("50%");
    expect(
      within(noSegment).getByTestId("prediction-bar-percent-no")
    ).toHaveTextContent("50%");
    expect(screen.queryByTestId("prediction-fallback-percent-yes")).toBeNull();
  });

  it("2 исхода: blue/pink Twitch и порядок fallback для пустого цвета", () => {
    expect(
      resolveOutcomeColors([
        outcome("a", "A", 1, "BLUE"),
        outcome("b", "B", 1, "pink"),
      ])
    ).toEqual([PAIR_BLUE, PAIR_PINK]);
    expect(
      resolveOutcomeColors([outcome("a", "A", 1, ""), outcome("b", "B", 1, "")])
    ).toEqual([...PAIR_PALETTE]);
    expect(
      resolveOutcomeColors([
        outcome("a", "A", 1, "pink"),
        outcome("b", "B", 1, ""),
      ])
    ).toEqual([PAIR_PINK, PAIR_BLUE]);
  });

  it("2 исхода: компактные суммы и проценты в полосе", () => {
    render(
      <PredictionsView
        view={makeView({
          outcomes: [
            outcome("a", "Да", 1200, "blue"),
            outcome("b", "Нет", 300, "pink"),
          ],
        })}
      />
    );

    expect(screen.getByTestId("prediction-points-a")).toHaveTextContent("1.2K");
    expect(screen.getByTestId("prediction-points-b")).toHaveTextContent("300");
    expect(screen.getByTestId("prediction-bar-percent-a")).toHaveTextContent(
      "80%"
    );
    expect(screen.getByTestId("prediction-bar-percent-b")).toHaveTextContent(
      "20%"
    );
  });

  it("2 исхода: нулевые ставки дают равные 50/50", () => {
    render(
      <PredictionsView
        view={makeView({
          outcomes: [
            outcome("a", "Да", 0, "blue"),
            outcome("b", "Нет", 0, "pink"),
          ],
        })}
      />
    );

    expect(screen.getByTestId("prediction-points-a")).toHaveTextContent("0");
    expect(screen.getByTestId("prediction-points-b")).toHaveTextContent("0");
    expect(screen.getByTestId("prediction-segment-a").style.flexGrow).toBe(
      "50"
    );
    expect(screen.getByTestId("prediction-segment-b").style.flexGrow).toBe(
      "50"
    );
    expect(screen.getByTestId("prediction-bar-percent-a")).toHaveTextContent(
      "50%"
    );
    expect(screen.getByTestId("prediction-bar-percent-b")).toHaveTextContent(
      "50%"
    );
  });

  it("2 исхода: крошечная доля переносит процент в верхнюю область", () => {
    render(
      <PredictionsView
        view={makeView({
          outcomes: [
            outcome("a", "Почти всё", 999, "blue"),
            outcome("b", "Почти ничего", 1, "pink"),
          ],
        })}
      />
    );

    expect(screen.getByTestId("prediction-segment-b")).toBeTruthy();
    expect(screen.queryByTestId("prediction-bar-percent-b")).toBeNull();
    expect(
      screen.getByTestId("prediction-fallback-percent-b")
    ).toHaveTextContent("<1%");
    expect(screen.getByTestId("prediction-legend-b")).toHaveTextContent("<1%");
    expect(screen.getByTestId("prediction-bar-percent-a")).toHaveTextContent(
      "100%"
    );
  });

  it("3+ исходов: своя палитра и легенда без переноса для 5 исходов", () => {
    const outcomes = [
      outcome("a", "Альфа", 500, "blue"),
      outcome("b", "Бета", 300, "pink"),
      outcome("c", "Гамма", 100, "blue"),
      outcome("d", "Дельта", 60, "pink"),
      outcome("e", "Эпсилон", 40, "blue"),
    ];

    render(<PredictionsView view={makeView({ outcomes })} />);

    expect(screen.getByTestId("obs-predictions")).toHaveAttribute(
      "data-layout",
      "multi"
    );
    const legend = screen.getByTestId("predictions-legend");
    expect(legend.className).not.toContain("legendWrapped");
    expect(legend.style.gridTemplateColumns).toContain("repeat(5");
    expect(legendItems()).toHaveLength(5);

    outcomes.forEach((item, index) => {
      expect(screen.getByTestId(`prediction-legend-${item.id}`)).toBeTruthy();
      expect(
        screen.getByTestId(`prediction-segment-${item.id}`).firstElementChild
      ).toHaveStyle({
        backgroundColor: MULTI_OUTCOME_PALETTE[index],
      });
    });
    expect(MULTI_OUTCOME_PALETTE[0]).not.toBe(PAIR_BLUE);
    expect(MULTI_OUTCOME_PALETTE[1]).not.toBe(PAIR_PINK);
  });

  it("3+ исходов: 10 исходов дают легенду в два ряда из 5 колонок", () => {
    const outcomes = Array.from({ length: 10 }, (_, index) =>
      outcome(
        `o${index + 1}`,
        `Вариант ${index + 1}`,
        (10 - index) * 100,
        index % 2 === 0 ? "blue" : "pink"
      )
    );

    render(<PredictionsView view={makeView({ outcomes })} />);

    const legend = screen.getByTestId("predictions-legend");
    expect(legend.className).toContain("legendWrapped");
    expect(legend.style.gridTemplateColumns).toContain("repeat(5");
    expect(legendItems()).toHaveLength(10);
    expect(legendColumnCount(5)).toBe(5);
    expect(legendColumnCount(6)).toBe(3);
    expect(legendColumnCount(10)).toBe(5);
  });

  it("3+ исходов: крошечная доля показывает процент в легенде, а не в полосе", () => {
    render(
      <PredictionsView
        view={makeView({
          outcomes: [
            outcome("a", "Большой", 1000, "blue"),
            outcome("b", "Средний", 500, "pink"),
            outcome("c", "Крошка", 5, "blue"),
          ],
        })}
      />
    );

    expect(screen.getByTestId("prediction-segment-c")).toBeTruthy();
    expect(screen.queryByTestId("prediction-bar-percent-c")).toBeNull();
    expect(
      screen.getByTestId("prediction-fallback-percent-c")
    ).toHaveTextContent("<1%");
    expect(screen.getByTestId("prediction-legend-c")).toHaveTextContent("<1%");
    expect(screen.getByTestId("prediction-points-c")).toHaveTextContent("5");
  });

  it("3+ исходов: исход без баллов скрыт в полосе, но виден в легенде с 0%", () => {
    render(
      <PredictionsView
        view={makeView({
          outcomes: [
            outcome("a", "Да", 1000, "blue"),
            outcome("b", "Нет", 500, "pink"),
            outcome("c", "Ничья", 0, "blue"),
          ],
        })}
      />
    );

    expect(screen.queryByTestId("prediction-segment-c")).toBeNull();
    expect(screen.getByTestId("prediction-legend-c")).toHaveTextContent(
      "Ничья"
    );
    expect(screen.getByTestId("prediction-points-c")).toHaveTextContent("0");
    expect(
      screen.getByTestId("prediction-fallback-percent-c")
    ).toHaveTextContent("0%");
    expect(screen.queryByTestId("prediction-bar-percent-c")).toBeNull();
    expect(screen.getByTestId("prediction-segment-a")).toBeTruthy();
    expect(screen.getByTestId("prediction-segment-b")).toBeTruthy();
  });

  it("locked: вместо таймера Закрыто, полоса и суммы остаются", () => {
    render(
      <PredictionsView
        view={makeView({
          display: "locked",
          outcomes: [
            outcome("a", "Да", 1200, "blue"),
            outcome("b", "Нет", 300, "pink"),
          ],
        })}
      />
    );

    expect(screen.getByTestId("predictions-timer")).toHaveTextContent(
      "Закрыто"
    );
    expect(screen.queryByTestId("predictions-result")).toBeNull();
    expect(screen.getByTestId("prediction-segment-a")).toBeTruthy();
    expect(screen.getByTestId("prediction-points-a")).toHaveTextContent("1.2K");
  });

  it("locked для 3+ исходов показывает Закрыто в центральной строке", () => {
    render(
      <PredictionsView
        view={makeView({
          display: "locked",
          outcomes: [
            outcome("a", "Да", 500),
            outcome("b", "Нет", 300),
            outcome("c", "Может", 200),
          ],
        })}
      />
    );

    expect(screen.getByTestId("predictions-timer")).toHaveTextContent(
      "Закрыто"
    );
    expect(screen.getByTestId("prediction-segment-a")).toBeTruthy();
    expect(screen.getByTestId("prediction-legend-c")).toBeTruthy();
  });

  it("result: победитель подсвечен, проигравший приглушён, строка победителя", () => {
    render(
      <PredictionsView
        view={makeView({
          display: "result",
          winnerOutcomeId: "a",
          outcomes: [
            outcome("a", "Да", 800, "blue"),
            outcome("b", "Нет", 200, "pink"),
          ],
        })}
      />
    );

    const winnerSegment = screen.getByTestId("prediction-segment-a");
    const loserSegment = screen.getByTestId("prediction-segment-b");
    expect(winnerSegment).toHaveAttribute("data-winner", "true");
    expect(winnerSegment.className).toContain("segmentWinner");
    expect(loserSegment).toHaveAttribute("data-dimmed", "true");
    expect(loserSegment.className).toContain("segmentLoser");

    const winnerLegend = screen.getByTestId("prediction-legend-a");
    const loserLegend = screen.getByTestId("prediction-legend-b");
    expect(winnerLegend).toHaveAttribute("data-winner", "true");
    expect(winnerLegend).not.toHaveAttribute("data-dimmed");
    expect(loserLegend).toHaveAttribute("data-dimmed", "true");
    expect(loserLegend.className).toContain("dimmed");

    expect(screen.getByTestId("predictions-result")).toHaveTextContent(
      "Победил: Да — 80%"
    );
    expect(screen.queryByTestId("predictions-timer")).toBeNull();
  });

  it("result для 3+ исходов приглушает проигравших в легенде и полосе", () => {
    render(
      <PredictionsView
        view={makeView({
          display: "result",
          winnerOutcomeId: "b",
          outcomes: [
            outcome("a", "Альфа", 400),
            outcome("b", "Бета", 300),
            outcome("c", "Гамма", 200),
            outcome("d", "Дельта", 100),
          ],
        })}
      />
    );

    expect(screen.getByTestId("prediction-segment-b")).toHaveAttribute(
      "data-winner",
      "true"
    );
    expect(screen.getByTestId("prediction-segment-b").className).toContain(
      "segmentWinner"
    );
    expect(screen.getByTestId("prediction-segment-a")).toHaveAttribute(
      "data-dimmed",
      "true"
    );
    expect(screen.getByTestId("prediction-legend-a")).toHaveAttribute(
      "data-dimmed",
      "true"
    );
    expect(screen.getByTestId("prediction-legend-b")).not.toHaveAttribute(
      "data-dimmed"
    );
    expect(screen.getByTestId("predictions-result")).toHaveTextContent(
      "Победил: Бета — 30%"
    );
  });

  it("длинные заголовок и имена получают классы обрезки", () => {
    const longTitle =
      "Очень длинный заголовок прогноза, который занимает больше двух строк и должен обрезаться";
    const longName =
      "Очень длинное название исхода, которое должно обрезаться многоточием";
    const otherName =
      "Ещё одно очень длинное название второго исхода для проверки";

    render(
      <PredictionsView
        view={makeView({
          title: longTitle,
          outcomes: [outcome("a", longName, 700), outcome("b", otherName, 300)],
        })}
      />
    );

    const title = screen.getByTestId("predictions-title");
    expect(title).toHaveTextContent(longTitle);
    expect(title.className).toContain("title");
    expect(screen.getByText(longName).className).toContain("pairName");
    expect(screen.getByText(otherName).className).toContain("pairName");
  });

  it("result: длинное имя победителя обрезается, процент остаётся видимым", () => {
    const longWinner =
      "Очень длинное название победившего исхода, которое не помещается в строку";

    render(
      <PredictionsView
        view={makeView({
          display: "result",
          winnerOutcomeId: "a",
          outcomes: [outcome("a", longWinner, 800), outcome("b", "Нет", 200)],
        })}
      />
    );

    const result = screen.getByTestId("predictions-result");
    expect(result).toHaveTextContent(`Победил: ${longWinner} — 80%`);
    expect(within(result).getByText(longWinner).className).toContain(
      "winnerName"
    );
    expect(within(result).getByText("80%").className).toContain(
      "winnerPercent"
    );
  });

  it("3+ исходов: длинное имя в легенде имеет класс обрезки", () => {
    const longName =
      "Очень длинное название исхода в легенде, которое должно обрезаться";

    render(
      <PredictionsView
        view={makeView({
          outcomes: [
            outcome("a", longName, 500),
            outcome("b", "Бета", 300),
            outcome("c", "Гамма", 200),
          ],
        })}
      />
    );

    expect(screen.getByText(longName).className).toContain("legendTitle");
  });

  it("правило вписывания подписи детерминировано", () => {
    expect(canFitBarLabel("50%", 50, "pair")).toBe(true);
    expect(canFitBarLabel("100%", 100, "pair")).toBe(true);
    expect(canFitBarLabel("1%", 1, "pair")).toBe(false);
    expect(canFitBarLabel("10%", 10, "multi")).toBe(true);
    expect(canFitBarLabel("4%", 4.5, "multi")).toBe(false);
    expect(canFitBarLabel("0%", 0, "multi")).toBe(false);
  });

  it("цвет текста выбирается по контрасту с фоном", () => {
    expect(resolveTextColor(PAIR_BLUE)).toBe("#ffffff");
    expect(resolveTextColor(PAIR_PINK)).toBe("#ffffff");
    expect(resolveTextColor(MULTI_OUTCOME_PALETTE[4]!)).toBe("#10121f");
    expect(resolveTextColor("#000000")).toBe("#ffffff");
  });
});
