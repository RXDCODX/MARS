import { useEffect, useState } from "react";

import { tekkenApi, type TekkenOverlayDto } from "@/shared/api/tekken";
import { messageOf } from "@/shared/types/OperationResult";
import { formatSignedPoints } from "@/shared/utils/tekken-ui";

import styles from "./TekkenOverlay.module.scss";

const OVERLAY_POLL_INTERVAL_MS = 10_000;

type BalanceSign = "positive" | "negative" | "neutral";

const BALANCE_LABELS: Record<BalanceSign, string> = {
  positive: "Положительный баланс",
  negative: "Отрицательный баланс",
  neutral: "Нулевой баланс",
};

function getBalanceSign(pointsBalance: number): BalanceSign {
  if (pointsBalance > 0) {
    return "positive";
  }

  return pointsBalance < 0 ? "negative" : "neutral";
}

function formatWinrate(wins: number, losses: number): string {
  const total = wins + losses;

  if (total <= 0) {
    return "—";
  }

  return `${Math.round((wins / total) * 100)}%`;
}

interface TekkenOverlayCardProps {
  data: TekkenOverlayDto;
}

/**
 * Полноэкранная панель статистики для OBS. Прозрачна, когда слежение не
 * ведётся и ошибок нет; при ошибке остаётся видимой и показывает последние
 * известные данные.
 */
export const TekkenOverlayCard = ({ data }: TekkenOverlayCardProps) => {
  const { isTracking, target, stats, errorMessage } = data;
  const isVisible =
    (isTracking && target !== null && stats !== null) || Boolean(errorMessage);

  if (!isVisible) {
    return null;
  }

  const balanceSign = stats ? getBalanceSign(stats.pointsBalance) : null;
  const state = stats ? (errorMessage ? "stats-error" : "stats") : "error-only";

  return (
    <aside
      className={styles.card}
      data-testid="tekken-overlay"
      data-state={state}
      data-balance={balanceSign ?? undefined}
      aria-label="Статистика Tekken 8"
    >
      <div className={styles.frame}>
        {stats && (
          <dl className={styles.stage}>
            <div className={`${styles.metric} ${styles.wins}`}>
              <dt className={styles.label}>Победы</dt>
              <dd className={styles.value} data-testid="tekken-wins">
                {stats.wins}
              </dd>
            </div>
            <div className={`${styles.metric} ${styles.winrate}`}>
              <dt className={styles.label}>Винрейт</dt>
              <dd className={styles.value} data-testid="tekken-winrate">
                {formatWinrate(stats.wins, stats.losses)}
              </dd>
            </div>
            <div className={`${styles.metric} ${styles.losses}`}>
              <dt className={styles.label}>Поражения</dt>
              <dd className={styles.value} data-testid="tekken-losses">
                {stats.losses}
              </dd>
            </div>
            <div className={`${styles.metric} ${styles.balance}`}>
              <dt className={styles.label}>Баланс</dt>
              <dd className={styles.value} data-testid="tekken-balance">
                {formatSignedPoints(stats.pointsBalance)}
              </dd>
            </div>
          </dl>
        )}

        {errorMessage && (
          <p className={styles.error} role="alert">
            {errorMessage}
          </p>
        )}

        {stats && balanceSign && (
          <div
            className={styles.bar}
            data-testid="tekken-balance-bar"
            data-balance={balanceSign}
            role="img"
            aria-label={BALANCE_LABELS[balanceSign]}
          />
        )}
      </div>
    </aside>
  );
};

const TekkenOverlay = () => {
  const [data, setData] = useState<TekkenOverlayDto | null>(null);
  const [requestError, setRequestError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    let inFlight = false;

    const poll = async () => {
      if (inFlight) {
        return;
      }

      inFlight = true;

      try {
        const next = await tekkenApi.getOverlay();

        if (!active) {
          return;
        }

        setData(next);
        setRequestError(null);
      } catch (error) {
        if (!active) {
          return;
        }

        setRequestError(
          messageOf(error, "Не удалось получить статистику Tekken")
        );
      } finally {
        inFlight = false;
      }
    };

    void poll();
    const timer = window.setInterval(() => {
      void poll();
    }, OVERLAY_POLL_INTERVAL_MS);

    return () => {
      active = false;
      window.clearInterval(timer);
    };
  }, []);

  if (!data && !requestError) {
    return null;
  }

  const effectiveData: TekkenOverlayDto = data
    ? { ...data, errorMessage: data.errorMessage ?? requestError }
    : {
        isTracking: false,
        target: null,
        stats: null,
        errorMessage: requestError,
        lastSuccessAtUtc: null,
      };

  return <TekkenOverlayCard data={effectiveData} />;
};

export default TekkenOverlay;
