import { useEffect, useState } from "react";

import TekkenAvatar from "@/components/TekkenAvatar";
import { tekkenApi, type TekkenOverlayDto } from "@/shared/api/tekken";
import { messageOf } from "@/shared/types/OperationResult";
import {
  formatLostPoints,
  formatSignedPoints,
  formatUpdatedTime,
} from "@/shared/utils/tekken-ui";

import styles from "./TekkenOverlay.module.scss";

const OVERLAY_POLL_INTERVAL_MS = 10_000;

interface TekkenOverlayCardProps {
  data: TekkenOverlayDto;
}

/**
 * Карточка статистики для OBS. Прозрачна, когда слежение не ведётся и ошибок
 * нет; при ошибке остаётся видимой и показывает последние известные данные.
 */
export const TekkenOverlayCard = ({ data }: TekkenOverlayCardProps) => {
  const { isTracking, target, stats, errorMessage, lastSuccessAtUtc } = data;
  const isVisible = (isTracking && target !== null) || Boolean(errorMessage);

  if (!isVisible) {
    return null;
  }

  const rankName = stats?.currentRankName ?? target?.mainCharaRankName ?? null;
  const rankPoint =
    stats?.currentRankPoint ?? target?.mainCharaRankPoint ?? null;
  const subline = [
    target?.mainCharaName,
    rankName,
    rankPoint === null || rankPoint === undefined ? null : `${rankPoint} очк.`,
  ]
    .filter(Boolean)
    .join(" · ");
  const updatedAt = formatUpdatedTime(lastSuccessAtUtc);

  return (
    <aside
      className={styles.card}
      data-testid="tekken-overlay"
      aria-label="Статистика Tekken 8"
    >
      {target && (
        <div className={styles.identity}>
          <TekkenAvatar
            className={styles.avatar}
            avatarUrl={target.avatarUrl}
            name={target.playerName}
            platformLabel={target.platformLabel}
          />
          <div className={styles.identityText}>
            <span className={styles.name}>{target.playerName}</span>
            <span className={styles.subline}>
              {subline || target.platformLabel}
            </span>
          </div>
          <span className={styles.platform}>{target.platformLabel}</span>
        </div>
      )}

      {stats && (
        <>
          <div
            className={styles.record}
            aria-label={`Победы ${stats.wins}, поражения ${stats.losses}`}
          >
            <div className={styles.recordSide}>
              <span className={styles.recordLabel}>Победы</span>
              <strong className={styles.recordValue}>{stats.wins}</strong>
            </div>
            <span className={styles.recordDash} aria-hidden="true">
              –
            </span>
            <div className={styles.recordSide}>
              <span className={styles.recordLabel}>Поражения</span>
              <strong className={styles.recordValue}>{stats.losses}</strong>
            </div>
          </div>

          <dl className={styles.points}>
            <div>
              <dt>Получено</dt>
              <dd className={styles.positive}>
                {formatSignedPoints(stats.pointsGained)}
              </dd>
            </div>
            <div>
              <dt>Потеряно</dt>
              <dd className={styles.negative}>
                {formatLostPoints(stats.pointsLost)}
              </dd>
            </div>
            <div>
              <dt>Баланс</dt>
              <dd>{formatSignedPoints(stats.pointsBalance)}</dd>
            </div>
          </dl>
        </>
      )}

      {errorMessage && (
        <p className={styles.error} role="alert">
          {errorMessage}
        </p>
      )}

      {updatedAt && (
        <span className={styles.updated}>Обновлено: {updatedAt}</span>
      )}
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
