import { memo, useCallback, useEffect, useRef } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateStateEnum } from "@/shared/api";
import { assetUrl } from "@/shared/utils/publicAsset";

import { useBrowserTrackViewModel } from "../../../shared";
import { usePlayerStore } from "../../stores/usePlayerStore";
import { parseDurationToSeconds } from "../../utils";
import styles from "../SoundRequestPlayerClassic.module.scss";
import { useSeekableProgress } from "../useSeekableProgress";
import { useTrackProgress } from "../useTrackProgress";
import { VolumeSlider } from "../VolumeSlider";
import {
  MuteButton,
  PlayPauseButton,
  PreviousButton,
  SkipButton,
  StopButton,
  VideoStateButton,
} from "./Buttons";
import { ViewModeToggle } from "./ViewModeToggle";
import { useAddTrackModalStore } from "./stores/useAddTrackModalStore";

function PlayerToolbarComponent() {
  const openAddTrackModal = useAddTrackModalStore(state => state.open);
  const toolbarReference = useRef<HTMLDivElement>(null);
  const progressRatioReference = useRef(0);
  const {
    state,
    trackId,
    trackDuration,
    currentTrackProgress,
    browserTrackSource,
    hasCurrentQueueItem,
  } = usePlayerStore(
    useShallow(storeState => ({
      state: storeState.playerState?.state,
      trackId: storeState.playerState?.currentQueueItem?.track?.id,
      trackDuration:
        storeState.playerState?.currentQueueItem?.track?.duration || "PT0S",
      currentTrackProgress: storeState.playerState?.currentTrackProgress,
      browserTrackSource: storeState.playerState?.browserTrack ?? null,
      hasCurrentQueueItem: Boolean(storeState.playerState?.currentQueueItem),
    }))
  );

  const isBrowserTrack = Boolean(browserTrackSource) && !hasCurrentQueueItem;
  const browserTrack = useBrowserTrackViewModel(
    isBrowserTrack ? browserTrackSource : null
  );
  const isPlaying = isBrowserTrack
    ? true
    : state === PlayerStateStateEnum.Playing;
  const durationSec = browserTrack
    ? (browserTrack.durationSeconds ?? 0)
    : parseDurationToSeconds(trackDuration);

  const applyProgressFrame = useCallback((ratio: number) => {
    const element = toolbarReference.current;

    if (!element) {
      return;
    }

    const safeRatio = Math.min(Math.max(ratio, 0), 1);
    progressRatioReference.current = safeRatio;
    element.style.setProperty(
      "--track-progress",
      `${(safeRatio * 100).toFixed(2)}%`
    );
    element.style.setProperty("--track-progress-ratio", String(safeRatio));
  }, []);

  const seekHandlers = useSeekableProgress(
    durationSec,
    () => progressRatioReference.current,
    isBrowserTrack
  );
  const handleTrackFrame = useCallback(
    (ratio: number) => {
      if (!isBrowserTrack) {
        applyProgressFrame(ratio);
      }
    },
    [applyProgressFrame, isBrowserTrack]
  );

  useTrackProgress({
    durationSec,
    isPlaying: !isBrowserTrack && isPlaying,
    trackId: isBrowserTrack ? undefined : trackId,
    initialProgress: currentTrackProgress,
    onFrame: handleTrackFrame,
  });

  const browserProgressRatio = browserTrack?.progressRatio ?? null;
  useEffect(() => {
    if (browserProgressRatio !== null) {
      applyProgressFrame(browserProgressRatio);
    }
  }, [applyProgressFrame, browserProgressRatio]);

  return (
    <div
      ref={toolbarReference}
      className={styles.toolbar}
      data-testid="player-toolbar"
    >
      <div className={styles.toolbarInner}>
        <div className={styles.leftSection}>
          <ViewModeToggle />
          <button
            type="button"
            className={`${styles.tbBtn} ${styles.providerToggleButton} ${styles.youtubeProvider}`}
            onClick={openAddTrackModal}
            title="Заказать трек с YouTube"
            data-testid="button-youtube-add-track"
          >
            <span className={styles.providerButtonContent}>
              <img
                src={assetUrl("icons/providers/youtube.svg")}
                alt=""
                aria-hidden="true"
                className={styles.providerIcon}
                loading="lazy"
              />
              <span>YouTube</span>
            </span>
          </button>
        </div>

        <div className={styles.controlButtons}>
          <PreviousButton />
          <PlayPauseButton />
          <StopButton />
          <SkipButton />
          <MuteButton />
          <VideoStateButton />
        </div>

        <div className={styles.volumeWrap}>
          <VolumeSlider />
        </div>
      </div>
      <div
        className={styles.progressTrack}
        data-testid="player-progress"
        role="slider"
        tabIndex={isBrowserTrack ? -1 : 0}
        aria-label="Прогресс трека"
        aria-disabled={isBrowserTrack || undefined}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={Math.round(progressRatioReference.current * 100)}
        {...seekHandlers}
      >
        <div className={styles.progressFill} />
      </div>
    </div>
  );
}

export const PlayerToolbar = memo(PlayerToolbarComponent);
