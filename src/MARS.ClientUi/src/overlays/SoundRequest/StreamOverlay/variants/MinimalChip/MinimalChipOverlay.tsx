import { OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";
import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";

import styles from "./MinimalChipOverlay.module.scss";

/**
 * Вариант «Minimal Chip»: видео на весь кадр, чип с треком в верхнем углу и
 * толстая линия прогресса по нижнему краю.
 *
 * Минимум графики, но не минимум читаемости: заголовок остаётся крупным, а
 * видео ничем не перекрыто, кроме двух узких полос. Вариант для нарезок, где
 * важна каждая деталь картинки.
 */
export function MinimalChipOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-minimal-chip"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo
        className={info.isVideoMode ? styles.video : undefined}
        isHidden={!info.isVideoMode}
      />

      {!info.isAudioOnly && (
        <>
          <div className={styles.chip}>
            <span className={styles.titleRow}>
              <span className={styles.dot} aria-hidden="true" />
              <span className={styles.title}>{info.title}</span>
            </span>

            <span className={styles.metaRow}>
              <span className={styles.requester}>
                {info.isBrowserTrack && info.browserTrack ? (
                  <BrowserTrackBadge view={info.browserTrack} />
                ) : (
                  <RequesterInline
                    requester={info.requester}
                    avatarUrl={info.requesterAvatarUrl}
                    color={info.requesterColor}
                    avatarSize="1em"
                  />
                )}
              </span>
              <span className={styles.time}>
                {info.browserTrack
                  ? info.browserTrack.timeLabel
                  : info.hasDuration
                    ? `${info.elapsedLabel} / ${info.durationLabel}`
                    : info.elapsedLabel}
              </span>
            </span>
          </div>

          {info.hasDuration && (
            <OverlayProgress
              ratio={info.progressRatio}
              thickness={6}
              valueText={
                info.browserTrack
                  ? info.browserTrack.timeLabel
                  : `${info.elapsedLabel} из ${info.durationLabel}`
              }
              className={styles.progress}
            />
          )}
        </>
      )}
    </div>
  );
}
