import { useEffect, useState } from "react";

import { type TwitchUser } from "@/shared/api";
import { getApiBaseUrl } from "@/shared/api/api-config";

import styles from "./EmojiRoulette.module.scss";

export type EmojiRouletteOutcome = "Miss" | "SameEmoji" | "Jackpot";

export interface EmojiRouletteSlot {
  provider: string;
  scope: string;
  emoteId: string;
  name: string;
}

export interface EmojiRouletteResult {
  user: TwitchUser | null;
  slots: EmojiRouletteSlot[];
  outcome: EmojiRouletteOutcome;
  refundedPoints: number;
  refundedRedemptions: number;
}

/** Барабаны останавливаются по одному, а на 8-й секунде анимация завершается. */
export const REEL_STOP_TIMES_MS = [4500, 6000, 7500] as const;
export const TOTAL_DURATION_MS = 8000;

const SPIN_FRAME_MS = 100;

/** Русская форма слова для числа: 1 балл, 3 балла, 5 баллов. */
function plural(count: number, one: string, few: string, many: string): string {
  const absolute = Math.abs(count) % 100;
  const lastDigit = absolute % 10;

  if (absolute > 10 && absolute < 20) {
    return many;
  }

  if (lastDigit === 1) {
    return one;
  }

  return lastDigit >= 2 && lastDigit <= 4 ? few : many;
}

const pointsWord = (count: number) =>
  plural(count, "балл", "балла", "баллов");
const redemptionsWord = (count: number) =>
  plural(count, "погашение", "погашения", "погашений");

export function emoteImageUrl(slot: EmojiRouletteSlot): string {
  return `${getApiBaseUrl()}/api/Twitch/emotes/${slot.provider}/${slot.scope}/${slot.emoteId}/image`;
}

interface Properties {
  result: EmojiRouletteResult;
  onComplete: () => void;
}

export default function EmojiRoulette({ result, onComplete }: Properties) {
  const [elapsedMs, setElapsedMs] = useState(0);

  useEffect(() => {
    const startedAt = Date.now();
    const tick = () => {
      setElapsedMs(Math.min(Date.now() - startedAt, TOTAL_DURATION_MS));
    };

    const intervalId = globalThis.setInterval(tick, SPIN_FRAME_MS);
    const finishId = globalThis.setTimeout(onComplete, TOTAL_DURATION_MS);

    return () => {
      globalThis.clearInterval(intervalId);
      globalThis.clearTimeout(finishId);
    };
  }, [onComplete]);

  const { user, slots, outcome, refundedPoints, refundedRedemptions } = result;
  const displayName =
    user?.displayName || user?.userLogin || user?.twitchId || "Зритель";
  const userColor = user?.chatColor || "#ffffff";
  const prefersReducedMotion =
    globalThis.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches ?? false;
  const spinFrame = Math.floor(elapsedMs / SPIN_FRAME_MS);
  const resultVisible = elapsedMs >= REEL_STOP_TIMES_MS[2];
  const outcomeClassName =
    outcome === "Jackpot"
      ? styles.jackpot
      : outcome === "SameEmoji" && refundedPoints > 0
        ? styles.sameEmoji
        : styles.miss;
  const resultText =
    outcome === "Jackpot"
      ? `ДЖЕКПОТ! Возвращено ${refundedPoints} ${pointsWord(refundedPoints)} (${refundedRedemptions} ${redemptionsWord(refundedRedemptions)})`
      : outcome === "SameEmoji"
        ? refundedPoints > 0
          ? `+${refundedPoints} ${pointsWord(refundedPoints)} возвращено`
          : "возврат баллов не удался"
        : "Не повезло...";

  return (
    <div className={styles.root} data-testid="emoji-roulette-content">
      <div className={styles.panel}>
        <div
          className={styles.userName}
          style={{ color: userColor }}
          data-testid="text-user-name"
        >
          {displayName}
        </div>

        <div className={styles.reels}>
          {slots.slice(0, 3).map((slot, index) => {
            const spinning =
              !prefersReducedMotion && elapsedMs < REEL_STOP_TIMES_MS[index];
            const shown =
              spinning && slots.length > 0
                ? slots[(spinFrame + index) % slots.length]
                : slot;

            return (
              <div
                key={index}
                className={`${styles.reel} ${spinning ? styles.spinning : ""}`}
                data-testid={`reel-${index}`}
              >
                <img
                  className={styles.emote}
                  src={emoteImageUrl(shown)}
                  alt={shown.name}
                />
              </div>
            );
          })}
        </div>

        {resultVisible && (
          <div
            className={`${styles.result} ${outcomeClassName}`}
            data-testid="text-result"
          >
            {resultText}
          </div>
        )}
      </div>
    </div>
  );
}
