import { BrowserTrackBadge } from "../../../shared";
import { CustomMarquee } from "../../components/CustomMarquee";
import { RequesterInline } from "../../components/RequesterInline";
import { OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./TerminalOverlay.module.scss";

const BAR_LENGTH = 16;

/**
 * Вариант «Terminal»: консольная панель поверх видео — моноширинный текст,
 * бегущая строка названия и ASCII-прогресс.
 */
export function TerminalOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  const percent = Math.round(
    Math.min(Math.max(info.progressRatio, 0), 1) * 100
  );
  const filled = Math.round((percent / 100) * BAR_LENGTH);
  const bar = `${"#".repeat(filled)}${"-".repeat(BAR_LENGTH - filled)}`;

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-terminal"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo className={styles.video} isHidden={!info.isVideoMode} />

      {!info.isAudioOnly && (
        <div className={styles.panel}>
          <div className={styles.prompt}>
            <span className={styles.caret} aria-hidden="true">
              ▌
            </span>
            <span>now playing</span>
          </div>

          <div className={styles.line}>
            <span className={styles.key}>playing:</span>
            <span className={styles.value}>
              <CustomMarquee speed={70} trailingGapCount={4}>
                <span>
                  {info.title} — {info.authors}
                </span>
              </CustomMarquee>
            </span>
          </div>

          <div className={styles.line}>
            <span className={styles.key}>requested_by:</span>
            <span className={styles.value}>
              {info.isBrowserTrack && info.browserTrack ? (
                <BrowserTrackBadge view={info.browserTrack} />
              ) : (
                <RequesterInline
                  requester={info.requester}
                  avatarUrl={info.requesterAvatarUrl}
                  color={info.requesterColor}
                />
              )}
            </span>
          </div>

          <div
            className={styles.progressLine}
            role="progressbar"
            aria-label="Прогресс трека"
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={percent}
            aria-valuetext={
              info.browserTrack
                ? info.browserTrack.timeLabel
                : `${info.elapsedLabel} из ${info.durationLabel}`
            }
          >
            {info.hasDuration && <span className={styles.bar}>[{bar}]</span>}
            <span className={styles.time}>
              {info.browserTrack
                ? info.browserTrack.timeLabel
                : `${info.elapsedLabel}/${info.durationLabel}`}
            </span>
          </div>
        </div>
      )}
    </div>
  );
}
