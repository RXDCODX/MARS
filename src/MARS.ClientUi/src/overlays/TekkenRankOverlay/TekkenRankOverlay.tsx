import type { TekkenOverlayDto } from "@/shared/api/tekken";
import {
  isTekkenOverlayVisible,
  useTekkenOverlayData,
} from "@/shared/hooks/useTekkenOverlayData";

import {
  characterIconUrl,
  isPortraitCharacterIcon,
  rankIconUrl,
} from "./tekkenRankAssets";
import { buildTekkenRankProgress } from "./tekkenRankProgress";

import styles from "./TekkenRankOverlay.module.scss";

interface TekkenRankOverlayCardProps {
  data: TekkenOverlayDto;
}

/**
 * Оверлей прогресса ранга Tekken 8 для OBS: прозрачный фон, блок по центру,
 * очки ранга, полоса прогресса и ранги вокруг иконки персонажа.
 */
export const TekkenRankOverlayCard = ({ data }: TekkenRankOverlayCardProps) => {
  if (!isTekkenOverlayVisible(data)) {
    return null;
  }

  const hasData = data.stats !== null || data.target !== null;

  if (!hasData) {
    return (
      <aside
        className={styles.overlay}
        data-testid="tekken-rank-overlay"
        data-state="error-only"
        aria-label="Прогресс ранга Tekken 8"
      >
        <div className={styles.errorOnlyCard}>
          <p className={styles.error} role="alert">
            {data.errorMessage}
          </p>
        </div>
      </aside>
    );
  }

  const view = buildTekkenRankProgress(data);
  const state = data.errorMessage ? "rank-error" : "rank";
  const isCompact = view.mode === "below-tgs";
  const currentName = view.rankName ?? "—";
  const characterAlt = view.characterName ?? "Персонаж";
  const isPortraitCharacter = isPortraitCharacterIcon(view.characterId);

  return (
    <aside
      className={styles.overlay}
      data-testid="tekken-rank-overlay"
      data-state={state}
      data-rank-mode={view.mode}
      aria-label="Прогресс ранга Tekken 8"
    >
      <div className={styles.card}>
        <div className={styles.stack}>
          <div className={styles.pointsPlate}>
            <span
              className={styles.pointsValue}
              data-testid="tekken-rank-points"
            >
              {view.formattedPoints}
            </span>
          </div>

          {view.showBar && (
            <div
              className={styles.barShell}
              data-testid="tekken-rank-bar"
              role="img"
              aria-label={`Прогресс ранга ${Math.round(view.progressPercent)}%`}
            >
              <div className={styles.barTrack}>
                <div
                  className={styles.barFill}
                  data-testid="tekken-rank-progress"
                  style={{ width: `${view.progressPercent}%` }}
                />
                {view.showMarker && (
                  <span
                    className={styles.barMarker}
                    data-testid="tekken-rank-marker"
                    style={{ left: `${view.progressPercent}%` }}
                  />
                )}
              </div>
            </div>
          )}

          <div
            className={`${styles.ranks} ${isCompact ? styles.ranksCompact : ""}`}
          >
            <div
              className={`${styles.rankSlot} ${styles.rankSlotLeft}`}
              data-testid="tekken-rank-current"
            >
              <img
                className={styles.rankIcon}
                src={rankIconUrl(view.rankId)}
                alt=""
                draggable={false}
                data-testid="tekken-rank-current-icon"
              />
              <span
                className={styles.rankName}
                data-testid="tekken-rank-current-name"
              >
                {currentName}
              </span>
              {view.currentBoundLabel && (
                <span
                  className={styles.rankBound}
                  data-testid="tekken-rank-current-bound"
                >
                  {view.currentBoundLabel}
                </span>
              )}
            </div>

            <div
              className={styles.character}
              data-testid="tekken-rank-character"
            >
              <img
                className={`${styles.characterIcon} ${
                  isPortraitCharacter ? styles.characterIconPortrait : ""
                }`}
                src={characterIconUrl(view.characterId)}
                alt={characterAlt}
                draggable={false}
                data-testid="tekken-rank-character-icon"
              />
            </div>

            {view.mode === "progress" && (
              <div
                className={`${styles.rankSlot} ${styles.rankSlotRight}`}
                data-testid="tekken-rank-next"
              >
                <img
                  className={styles.rankIcon}
                  src={rankIconUrl(view.nextRank?.id)}
                  alt=""
                  draggable={false}
                  data-testid="tekken-rank-next-icon"
                />
                <span
                  className={styles.rankName}
                  data-testid="tekken-rank-next-name"
                >
                  {view.nextRankName ?? "—"}
                </span>
                {view.nextBoundLabel && (
                  <span
                    className={styles.rankBound}
                    data-testid="tekken-rank-next-bound"
                  >
                    {view.nextBoundLabel}
                  </span>
                )}
              </div>
            )}

            {view.mode === "max" && (
              <div className={styles.maxSlot} data-testid="tekken-rank-max">
                <span className={styles.maxInfinity} aria-hidden="true">
                  ∞
                </span>
                <span className={styles.maxLabel}>Максимальный ранг</span>
              </div>
            )}
          </div>

          {data.errorMessage && (
            <p className={styles.error} role="alert">
              {data.errorMessage}
            </p>
          )}
        </div>
      </div>
    </aside>
  );
};

const TekkenRankOverlay = () => {
  const data = useTekkenOverlayData();

  return data ? <TekkenRankOverlayCard data={data} /> : null;
};

export default TekkenRankOverlay;
