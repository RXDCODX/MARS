import { Music } from "lucide-react";

import { OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./LowerThirdOverlay.module.scss";
import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";

/**
 * Вариант «Lower Third»: видео на весь кадр, плашка с треком прижата к низу.
 *
 * Плашка занимает почти всю ширину карточки и растёт от левого края — так на
 * кадре 400×400 заголовок читается без увеличения, а видео остаётся главным
 * элементом. Зелёная полоса слева — акцент варианта, он же виден в списке тем.
 */
export function LowerThirdOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-lower-third"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo
        className={info.isVideoMode ? styles.video : undefined}
        isHidden={!info.isVideoMode}
      />

      {!info.isAudioOnly && (
        <div className={styles.plate}>
          <span className={styles.cover}>
            {info.artworkUrl ? (
              <img src={info.artworkUrl} alt="" />
            ) : (
              <Music size={26} aria-hidden="true" />
            )}
          </span>

          <span className={styles.body}>
            <span className={styles.title}>{info.title}</span>
            <span className={styles.meta}>
              {info.authors}
              {info.isBrowserTrack && info.browserTrack ? (
                <>
                  {" "}
                  · <BrowserTrackBadge view={info.browserTrack} />
                </>
              ) : (
                <>
                  {" "}
                  · заказал{" "}
                  <RequesterInline
                    requester={info.requester}
                    avatarUrl={info.requesterAvatarUrl}
                    color={info.requesterColor}
                  />
                </>
              )}
            </span>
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
          </span>

          <span className={styles.time}>
            {info.browserTrack
              ? info.browserTrack.timeLabel
              : info.hasDuration
                ? `${info.elapsedLabel} / ${info.durationLabel}`
                : info.elapsedLabel}
          </span>
        </div>
      )}
    </div>
  );
}
