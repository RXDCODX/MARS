import { Spin } from "antd";
import { CSSProperties, memo, type ReactNode } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateStateEnum } from "@/shared/api";
import { assetUrl } from "@/shared/utils/publicAsset";

import {
  PROVIDER_SPOTIFY,
  PROVIDER_YOUTUBE,
  useSoundRequestProvider,
} from "../../hooks";
import { usePlayerStore } from "../../stores/usePlayerStore";
import { parseDurationToSeconds } from "../../utils";
import styles from "../SoundRequestPlayerClassic.module.scss";
import { useTrackProgress } from "../useTrackProgress";
import { VolumeSlider } from "../VolumeSlider";
import {
  AddTrackButton,
  MuteButton,
  PlayPauseButton,
  PreviousButton,
  SkipButton,
  StopButton,
  VideoStateButton,
} from "./Buttons";
import { ViewModeToggle } from "./ViewModeToggle";

const PROVIDER_ICONS = {
  [PROVIDER_YOUTUBE]: assetUrl("icons/providers/youtube.svg"),
  [PROVIDER_SPOTIFY]: assetUrl("icons/providers/spotify.svg"),
} as const;

function PlayerToolbarComponent() {
  const { state, trackId, trackDuration, currentTrackProgress } =
    usePlayerStore(
      useShallow(storeState => ({
        state: storeState.playerState?.state,
        trackId: storeState.playerState?.currentQueueItem?.track?.id,
        trackDuration:
          storeState.playerState?.currentQueueItem?.track?.duration || "PT0S",
        currentTrackProgress: storeState.playerState?.currentTrackProgress,
      }))
    );

  const {
    provider,
    isDisabled: isProviderButtonDisabled,
    toggle: toggleProvider,
  } = useSoundRequestProvider();

  const isPlaying = state === PlayerStateStateEnum.Playing;
  const durationSec = parseDurationToSeconds(trackDuration);
  const progress = useTrackProgress({
    durationSec,
    isPlaying,
    trackId,
    initialProgress: currentTrackProgress,
  });

  const progressStyle = {
    "--track-progress": `${Math.round(progress * 100)}%`,
  } as CSSProperties;

  const providerIconUrl = PROVIDER_ICONS[provider];
  const providerColorClass =
    provider === PROVIDER_SPOTIFY
      ? styles.spotifyProvider
      : styles.youtubeProvider;
  const providerButtonClassName = [
    styles.tbBtn,
    styles.providerToggleButton,
    providerColorClass,
  ].join(" ");

  const providerButtonContent: ReactNode = isProviderButtonDisabled ? (
    <span className={styles.providerButtonContent}>
      <Spin size="small" />
      <span>{provider}</span>
    </span>
  ) : (
    <span className={styles.providerButtonContent}>
      <img
        src={providerIconUrl}
        alt={`${provider} icon`}
        className={styles.providerIcon}
        loading="lazy"
      />
      <span>{provider}</span>
    </span>
  );

  return (
    <div
      className={styles.toolbar}
      style={progressStyle}
      data-testid="player-toolbar"
    >
      <div className={styles.toolbarInner}>
        <div className={styles.leftSection}>
          <ViewModeToggle />
          <AddTrackButton />
          <button
            type="button"
            className={providerButtonClassName}
            onClick={() => void toggleProvider()}
            disabled={isProviderButtonDisabled}
            title={`Провайдер SoundRequest: ${provider}`}
            data-testid="button-provider-toggle"
          >
            {providerButtonContent}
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
    </div>
  );
}

export const PlayerToolbar = memo(PlayerToolbarComponent);
