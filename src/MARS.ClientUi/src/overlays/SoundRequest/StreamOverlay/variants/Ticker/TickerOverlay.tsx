import { CustomMarquee } from "../../components/CustomMarquee";

import { OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";
import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";

import styles from "./TickerOverlay.module.scss";

/**
 * Вариант «Ticker»: бегущая строка по верхнему краю и толстая линия прогресса
 * по нижнему.
 *
 * В кадре 400×400 строка остаётся читаемой за счёт крупного шрифта, а видео
 * между двумя полосами не перекрывается статичной плашкой — это самый
 * «эфирный» вариант из набора.
 */
export function TickerOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  const showUi = !info.isAudioOnly;

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-ticker"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo
        className={info.isVideoMode ? styles.video : undefined}
        isHidden={!info.isVideoMode}
      />

      {showUi && (
        <>
          <div className={styles.ticker}>
            <CustomMarquee speed={70} trailingGapCount={4}>
              <span className={styles.item}>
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
                <span className={styles.separator} aria-hidden="true">
                  ●
                </span>
                <span className={styles.track}>
                  {info.authors} — {info.title}
                </span>
                <span className={styles.separator} aria-hidden="true">
                  ●
                </span>
                <span className={styles.time}>
                  {info.browserTrack
                    ? info.browserTrack.timeLabel
                    : info.hasDuration
                      ? `${info.elapsedLabel} / ${info.durationLabel}`
                      : info.elapsedLabel}
                </span>
              </span>
            </CustomMarquee>
          </div>

          {info.hasDuration && (
            <OverlayProgress
              ratio={info.progressRatio}
              thickness={5}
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
