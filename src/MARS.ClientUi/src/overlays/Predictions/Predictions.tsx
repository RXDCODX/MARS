import { type CSSProperties, type ReactNode, useEffect } from "react";

import {
  computePredictionShares,
  formatCountdown,
  type PredictionShare,
} from "./model";
import type { PredictionDisplay } from "./predictionMachine";
import styles from "./Predictions.module.scss";
import { preloadPredictionCues } from "./sound";
import type { PredictionOutcome } from "./types";
import {
  type PredictionOverlayView,
  usePredictionOverlay,
} from "./usePredictionOverlay";

export const PAIR_BLUE = "#3b6ff5";
export const PAIR_PINK = "#e0218a";

export const PAIR_PALETTE = [PAIR_BLUE, PAIR_PINK] as const;

/** Собственная палитра для 3–10 исходов: цвета Twitch здесь не используются. */
export const MULTI_OUTCOME_PALETTE = [
  "#2563eb",
  "#db2777",
  "#7c3aed",
  "#dc2626",
  "#d97706",
  "#059669",
  "#0891b2",
  "#65a30d",
  "#ea580c",
  "#c026d3",
] as const;

const DARK_TEXT = "#10121f";
const WHITE_TEXT = "#ffffff";

type Rgb = [red: number, green: number, blue: number];

function parseHexColor(value: string): Rgb | null {
  const hex = value.trim().replace(/^#/, "");

  if (hex.length === 3) {
    const red = Number.parseInt(hex[0]! + hex[0]!, 16);
    const green = Number.parseInt(hex[1]! + hex[1]!, 16);
    const blue = Number.parseInt(hex[2]! + hex[2]!, 16);

    return [red, green, blue].every(Number.isFinite)
      ? [red, green, blue]
      : null;
  }

  if (hex.length === 6) {
    const red = Number.parseInt(hex.slice(0, 2), 16);
    const green = Number.parseInt(hex.slice(2, 4), 16);
    const blue = Number.parseInt(hex.slice(4, 6), 16);

    return [red, green, blue].every(Number.isFinite)
      ? [red, green, blue]
      : null;
  }

  return null;
}

function linearChannel(channel: number): number {
  const value = channel / 255;

  return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
}

function relativeLuminance([red, green, blue]: Rgb): number {
  return (
    0.2126 * linearChannel(red) +
    0.7152 * linearChannel(green) +
    0.0722 * linearChannel(blue)
  );
}

const DARK_LUMINANCE = relativeLuminance(
  parseHexColor(DARK_TEXT) ?? [16, 18, 31]
);

/** Выбирает белый или тёмный цвет текста по контрасту с фоном сегмента. */
export function resolveTextColor(background: string): string {
  const rgb = parseHexColor(background);

  if (rgb === null) {
    return WHITE_TEXT;
  }

  const backgroundLuminance = relativeLuminance(rgb);
  const whiteContrast = (1 + 0.05) / (backgroundLuminance + 0.05);
  const darkContrast = (backgroundLuminance + 0.05) / (DARK_LUMINANCE + 0.05);

  return whiteContrast >= darkContrast ? WHITE_TEXT : DARK_TEXT;
}

/** Сопоставляет исходы с фиксированной палитрой, не меняя данные хука. */
export function resolveOutcomeColors(
  outcomes: readonly Pick<PredictionOutcome, "color">[]
): string[] {
  if (outcomes.length === 2) {
    const resolved = outcomes.map(outcome => {
      const token = outcome.color.trim().toLowerCase();

      if (token === "blue") {
        return PAIR_BLUE;
      }

      if (token === "pink") {
        return PAIR_PINK;
      }

      return null;
    });
    const used = new Set<string>();

    for (const color of resolved) {
      if (color !== null) {
        used.add(color);
      }
    }

    let fallbackIndex = 0;

    return resolved.map((color, index) => {
      if (color !== null) {
        return color;
      }

      while (
        fallbackIndex < PAIR_PALETTE.length &&
        used.has(PAIR_PALETTE[fallbackIndex])
      ) {
        fallbackIndex += 1;
      }

      const fallback =
        PAIR_PALETTE[fallbackIndex] ??
        PAIR_PALETTE[index % PAIR_PALETTE.length] ??
        PAIR_BLUE;
      used.add(fallback);

      return fallback;
    });
  }

  return outcomes.map(
    (_, index) =>
      MULTI_OUTCOME_PALETTE[index % MULTI_OUTCOME_PALETTE.length] ?? PAIR_BLUE
  );
}

export type PredictionLayout = "pair" | "multi";

const BAR_LABEL_METRICS: Record<
  PredictionLayout,
  { fontPx: number; paddingPx: number; stripPx: number }
> = {
  pair: { fontPx: 34, paddingPx: 38, stripPx: 920 },
  multi: { fontPx: 27, paddingPx: 24, stripPx: 920 },
};

/**
 * Детерминированное правило: поместится ли процент внутри сегмента.
 * Размеры масштабируются контейнерными единицами вместе, поэтому порог
 * считается в долях ширины полосы.
 */
export function canFitBarLabel(
  label: string,
  widthPercent: number,
  layout: PredictionLayout
): boolean {
  if (widthPercent <= 0) {
    return false;
  }

  const metrics = BAR_LABEL_METRICS[layout];
  const labelWidthPx = label.length * metrics.fontPx * 0.62;
  const requiredPercent =
    ((labelWidthPx + metrics.paddingPx) / metrics.stripPx) * 100;

  return widthPercent >= requiredPercent;
}

export function legendColumnCount(count: number): number {
  if (count <= 0) {
    return 1;
  }

  if (count <= 5) {
    return count;
  }

  return Math.ceil(count / 2);
}

interface ResolvedShare extends PredictionShare {
  textColor: string;
}

type OverlayStyle = CSSProperties & {
  "--seg-color"?: string;
  "--seg-index"?: number;
  "--dot-color"?: string;
};

function resolveShares(view: PredictionOverlayView): {
  layout: PredictionLayout;
  shares: ResolvedShare[];
} {
  const outcomes = view.prediction.outcomes;
  const layout: PredictionLayout = outcomes.length === 2 ? "pair" : "multi";
  const colors = resolveOutcomeColors(outcomes);
  const shares = computePredictionShares(outcomes).map((share, index) => {
    const color =
      colors[index] ??
      MULTI_OUTCOME_PALETTE[index % MULTI_OUTCOME_PALETTE.length] ??
      PAIR_BLUE;

    return { ...share, color, textColor: resolveTextColor(color) };
  });

  return { layout, shares };
}

function StatusSlot({
  display,
  secondsRemaining,
  winner,
}: {
  display: PredictionDisplay;
  secondsRemaining: number | null;
  winner: ResolvedShare | null;
}) {
  if (display === "result") {
    return (
      <div
        className={`${styles.status} ${styles.result}`}
        data-testid="predictions-result"
      >
        {winner === null ? (
          "Прогноз завершён"
        ) : (
          <span className={styles.winnerLine}>
            <span className={styles.winnerLead}>Победил:</span>{" "}
            <span className={styles.winnerName}>{winner.title}</span>{" "}
            <span className={styles.winnerDash}>—</span>{" "}
            <span className={styles.winnerPercent}>
              {winner.percentageLabel}
            </span>
          </span>
        )}
      </div>
    );
  }

  if (display === "locked") {
    return (
      <div
        className={`${styles.status} ${styles.locked}`}
        data-testid="predictions-timer"
      >
        Закрыто
      </div>
    );
  }

  const timerText =
    secondsRemaining === null ? "--:--" : formatCountdown(secondsRemaining);

  return (
    <div
      className={`${styles.status} ${styles.timer}`}
      data-testid="predictions-timer"
    >
      <span
        key={timerText}
        className={`${styles.timerValue} ${styles.popValue}`}
      >
        {timerText}
      </span>
    </div>
  );
}

function Segment({
  share,
  index,
  layout,
  isWinner,
  isLoser,
  alignClass,
  showLabel,
}: {
  share: ResolvedShare;
  index: number;
  layout: PredictionLayout;
  isWinner: boolean;
  isLoser: boolean;
  alignClass: string;
  showLabel: boolean;
}) {
  const style: OverlayStyle = {
    flexGrow: share.widthPercent,
    color: share.textColor,
    "--seg-color": share.color,
    "--seg-index": index,
  };
  const surfaceStyle: OverlayStyle = {
    backgroundColor: share.color,
  };

  return (
    <div
      className={[
        styles.segment,
        layout === "multi" ? styles.segmentMulti : "",
        alignClass,
        isWinner ? styles.segmentWinner : "",
        isLoser ? styles.segmentLoser : "",
      ]
        .filter(Boolean)
        .join(" ")}
      data-testid={`prediction-segment-${share.outcomeId}`}
      data-winner={isWinner ? "true" : undefined}
      data-dimmed={isLoser ? "true" : undefined}
      style={style}
    >
      <div className={styles.segmentSurface} style={surfaceStyle}>
        {showLabel ? (
          <span
            key={share.percentageLabel}
            className={`${styles.segmentPercent} ${styles.popValue}`}
            data-testid={`prediction-bar-percent-${share.outcomeId}`}
          >
            {share.percentageLabel}
          </span>
        ) : null}
      </div>
    </div>
  );
}

function PairOutcome({
  share,
  side,
  showInBar,
  isWinner,
  isLoser,
}: {
  share: ResolvedShare;
  side: "left" | "right";
  showInBar: boolean;
  isWinner: boolean;
  isLoser: boolean;
}) {
  const style: OverlayStyle = {
    backgroundColor: share.color,
    color: share.textColor,
    "--seg-color": share.color,
  };

  return (
    <div
      className={[
        styles.pairOutcome,
        side === "left" ? styles.pairOutcomeLeft : styles.pairOutcomeRight,
        isLoser ? styles.dimmed : "",
        isWinner ? styles.pairOutcomeWinner : "",
      ]
        .filter(Boolean)
        .join(" ")}
      data-testid={`prediction-legend-${share.outcomeId}`}
      data-winner={isWinner ? "true" : undefined}
      data-dimmed={isLoser ? "true" : undefined}
    >
      <span className={styles.pairName}>{share.title}</span>
      <span className={styles.pairMeta}>
        <span
          className={styles.pointsPill}
          data-testid={`prediction-points-${share.outcomeId}`}
          style={style}
        >
          <span key={share.pointsLabel} className={styles.popValue}>
            {share.pointsLabel}
          </span>
        </span>
        {showInBar ? null : (
          <span
            className={styles.fallbackPercent}
            data-testid={`prediction-fallback-percent-${share.outcomeId}`}
          >
            <span key={share.percentageLabel} className={styles.popValue}>
              {share.percentageLabel}
            </span>
          </span>
        )}
      </span>
    </div>
  );
}

export interface PredictionsViewProps {
  view: PredictionOverlayView;
}

/** Чистая презентационная часть оверлея: без хаба, сети и звука. */
export function PredictionsView({ view }: PredictionsViewProps): ReactNode {
  const { prediction, display, secondsRemaining } = view;
  const { layout, shares } = resolveShares(view);
  const winnerShare =
    display === "result"
      ? (shares.find(share => share.outcomeId === view.winnerOutcomeId) ?? null)
      : null;

  const isWinner = (share: ResolvedShare): boolean =>
    winnerShare !== null && share.outcomeId === winnerShare.outcomeId;
  const isLoser = (share: ResolvedShare): boolean =>
    winnerShare !== null && share.outcomeId !== winnerShare.outcomeId;

  const segments = shares.filter(share => share.widthPercent > 0);

  return (
    <div
      className={styles.overlay}
      data-testid="obs-predictions"
      data-display={display}
      data-layout={layout}
      data-outcome-count={shares.length}
    >
      <div className={styles.stage}>
        <h1
          className={styles.title}
          data-testid="predictions-title"
          title={prediction.title}
        >
          {prediction.title}
        </h1>

        {layout === "pair" ? (
          <div className={styles.pair}>
            <div className={styles.pairHeader}>
              <PairOutcome
                share={shares[0]!}
                side="left"
                showInBar={canFitBarLabel(
                  shares[0]!.percentageLabel,
                  shares[0]!.widthPercent,
                  layout
                )}
                isWinner={isWinner(shares[0]!)}
                isLoser={isLoser(shares[0]!)}
              />
              <StatusSlot
                display={display}
                secondsRemaining={secondsRemaining}
                winner={winnerShare}
              />
              <PairOutcome
                share={shares[1]!}
                side="right"
                showInBar={canFitBarLabel(
                  shares[1]!.percentageLabel,
                  shares[1]!.widthPercent,
                  layout
                )}
                isWinner={isWinner(shares[1]!)}
                isLoser={isLoser(shares[1]!)}
              />
            </div>

            <div className={styles.strip} data-testid="predictions-strip">
              {segments.map(share => {
                const originalIndex = shares.findIndex(
                  item => item.outcomeId === share.outcomeId
                );
                const alignClass =
                  originalIndex === 0
                    ? styles.segmentLeft
                    : styles.segmentRight;

                return (
                  <Segment
                    key={share.outcomeId}
                    share={share}
                    index={originalIndex}
                    layout={layout}
                    isWinner={isWinner(share)}
                    isLoser={isLoser(share)}
                    alignClass={alignClass}
                    showLabel={canFitBarLabel(
                      share.percentageLabel,
                      share.widthPercent,
                      layout
                    )}
                  />
                );
              })}
            </div>
          </div>
        ) : (
          <div className={styles.multi}>
            <div
              className={`${styles.legend} ${
                shares.length > 5 ? styles.legendWrapped : ""
              }`}
              data-testid="predictions-legend"
              style={{
                gridTemplateColumns: `repeat(${legendColumnCount(
                  shares.length
                )}, minmax(0, 1fr))`,
              }}
            >
              {shares.map(share => {
                const showInBar = canFitBarLabel(
                  share.percentageLabel,
                  share.widthPercent,
                  layout
                );
                const itemStyle: OverlayStyle = {
                  "--dot-color": share.color,
                };

                return (
                  <div
                    key={share.outcomeId}
                    className={[
                      styles.legendItem,
                      isLoser(share) ? styles.dimmed : "",
                      isWinner(share) ? styles.legendWinner : "",
                    ]
                      .filter(Boolean)
                      .join(" ")}
                    data-testid={`prediction-legend-${share.outcomeId}`}
                    data-winner={isWinner(share) ? "true" : undefined}
                    data-dimmed={isLoser(share) ? "true" : undefined}
                    style={itemStyle}
                  >
                    <span
                      className={styles.legendDot}
                      style={{ backgroundColor: share.color }}
                      aria-hidden="true"
                    />
                    <span className={styles.legendTitle}>{share.title}</span>
                    <span
                      className={styles.legendPoints}
                      data-testid={`prediction-points-${share.outcomeId}`}
                    >
                      <span key={share.pointsLabel} className={styles.popValue}>
                        {share.pointsLabel}
                      </span>
                    </span>
                    {showInBar ? null : (
                      <span
                        className={styles.legendPercent}
                        data-testid={`prediction-fallback-percent-${share.outcomeId}`}
                      >
                        <span
                          key={share.percentageLabel}
                          className={styles.popValue}
                        >
                          {share.percentageLabel}
                        </span>
                      </span>
                    )}
                  </div>
                );
              })}
            </div>

            <StatusSlot
              display={display}
              secondsRemaining={secondsRemaining}
              winner={winnerShare}
            />

            <div
              className={`${styles.strip} ${styles.stripMulti}`}
              data-testid="predictions-strip"
            >
              {segments.map((share, index) => (
                <Segment
                  key={share.outcomeId}
                  share={share}
                  index={index}
                  layout={layout}
                  isWinner={isWinner(share)}
                  isLoser={isLoser(share)}
                  alignClass={styles.segmentCenter}
                  showLabel={canFitBarLabel(
                    share.percentageLabel,
                    share.widthPercent,
                    layout
                  )}
                />
              ))}
            </div>
          </div>
        )}
      </div>
    </div>
  );
}

export default function Predictions(): ReactNode {
  useEffect(() => {
    preloadPredictionCues();
  }, []);

  const view = usePredictionOverlay();

  if (view === null) {
    return null;
  }

  return <PredictionsView view={view} />;
}
