import type { TekkenOverlayDto } from "@/shared/api/tekken";
import {
  isTekkenOverlayVisible,
  useTekkenOverlayData,
} from "@/shared/hooks/useTekkenOverlayData";
import { formatSignedPoints } from "@/shared/utils/tekken-ui";

import styles from "./TekkenOverlay.module.scss";
import {
  characterIconUrl,
  isPortraitCharacterIcon,
  rankIconUrl,
} from "./tekkenRankAssets";
import { buildTekkenRankProgress } from "./tekkenRankProgress";

function formatWinrate(wins: number, losses: number): string {
  const total = wins + losses;

  if (total <= 0) {
    return "—";
  }

  return `${Math.round((wins / total) * 100)}%`;
}

/** Потерянные очки приходят положительной величиной, показываем с минусом. */
function formatLostPoints(value: number): string {
  return value > 0 ? `−${value}` : "0";
}

interface StatPlateProperties {
  label: string;
  value: string;
  testId: string;
  toneClass: string;
}

function StatPlate({ label, value, testId, toneClass }: StatPlateProperties) {
  return (
    <div className={`${styles.statPlate} ${toneClass}`}>
      <dt className={styles.statLabel}>{label}</dt>
      <dd className={styles.statValue} data-testid={testId}>
        {value}
      </dd>
    </div>
  );
}

interface TekkenOverlayCardProperties {
  data: TekkenOverlayDto;
}

/**
 * Объединённый оверлей Tekken 8 для OBS: прозрачный фон, статистика матчей
 * сверху и прогресс ранга с иконкой персонажа ниже.
 */
export const TekkenOverlayCard = ({ data }: TekkenOverlayCardProperties) => {
  if (!isTekkenOverlayVisible(data)) {
    return null;
  }

  const hasData = data.stats !== null || data.target !== null;

  if (!hasData) {
    return (
      <aside
        className={styles.overlay}
        data-testid="tekken-overlay"
        data-state="error-only"
        aria-label="Статистика и прогресс ранга Tekken 8"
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

  const stats = data.stats;
  const wins = stats ? String(stats.wins) : "—";
  const winrate = stats ? formatWinrate(stats.wins, stats.losses) : "—";
  const losses = stats ? String(stats.losses) : "—";
  const pointsGained = stats ? formatSignedPoints(stats.pointsGained) : "—";
  const pointsLost = stats ? formatLostPoints(stats.pointsLost) : "—";

  return (
    <aside
      className={styles.overlay}
      data-testid="tekken-overlay"
      data-state={state}
      data-rank-mode={view.mode}
      aria-label="Статистика и прогресс ранга Tekken 8"
    >
      <div className={styles.card}>
        <div className={styles.stack}>
          <div className={styles.stats} data-testid="tekken-stats">
            <dl className={styles.statsRow}>
              <StatPlate
                label="ПОБЕДЫ"
                value={wins}
                testId="tekken-wins"
                toneClass={styles.statWins}
              />
              <StatPlate
                label="ВИНРЕЙТ"
                value={winrate}
                testId="tekken-winrate"
                toneClass={styles.statWinrate}
              />
              <StatPlate
                label="ПОРАЖЕНИЯ"
                value={losses}
                testId="tekken-losses"
                toneClass={styles.statLosses}
              />
            </dl>
            <dl className={`${styles.statsRow} ${styles.statsRowSecondary}`}>
              <StatPlate
                label="ЗАРАБОТАНО"
                value={pointsGained}
                testId="tekken-points-gained"
                toneClass={styles.statGained}
              />
              <StatPlate
                label="ПОТЕРЯНО"
                value={pointsLost}
                testId="tekken-points-lost"
                toneClass={styles.statLost}
              />
            </dl>
          </div>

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

const TekkenOverlay = () => {
  const data = useTekkenOverlayData();

  return data ? <TekkenOverlayCard data={data} /> : null;
};

export default TekkenOverlay;
