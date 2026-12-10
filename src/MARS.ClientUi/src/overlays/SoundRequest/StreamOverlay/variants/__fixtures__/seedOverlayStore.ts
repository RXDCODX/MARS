import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";

import { playingPlayerStateFixture } from "../../../Player/Variants/__fixtures__/playerFixtures";
import { useStreamOverlayStore } from "../../store/useStreamOverlayStore";

const PROGRESS_SECONDS = 102;

export interface OverlayStorySeed {
  withTrack?: boolean;
  progressSeconds?: number;
  /** Режим кадра: видео, обложка вместо видео или полностью прозрачный кадр. */
  videoState?: PlayerStateVideoStateEnum;
}

/**
 * Засев стора оверлея для историй и тестов.
 *
 * `getCurrentTimeRef` возвращает фиксированное время: плашка прогресса в
 * историях показывает 40% вместо нуля, а на стриме значение приходит из плеера.
 */
export const seedOverlayStore = (seed: OverlayStorySeed = {}): void => {
  const {
    withTrack = true,
    progressSeconds = PROGRESS_SECONDS,
    videoState = PlayerStateVideoStateEnum.Video,
  } = seed;

  const playerState = withTrack
    ? {
        ...playingPlayerStateFixture,
        state: PlayerStateStateEnum.Playing,
        videoState,
        currentTrackProgress: `PT${progressSeconds}S`,
      }
    : {
        ...playingPlayerStateFixture,
        state: PlayerStateStateEnum.Stopped,
        videoState,
        currentQueueItem: undefined,
        currentQueueItemId: undefined,
        currentTrackProgress: undefined,
      };

  useStreamOverlayStore.setState({
    playerState,
    currentProgressSeconds: withTrack ? progressSeconds : 0,
    hasUserInteracted: true,
    isInitialized: true,
    localVolume: 100,
    getCurrentTimeRef: withTrack ? () => progressSeconds : null,
  });
};

export const clearOverlayStore = (): void => {
  useStreamOverlayStore.setState({
    playerState: null,
    currentProgressSeconds: 0,
    getCurrentTimeRef: null,
  });
};
