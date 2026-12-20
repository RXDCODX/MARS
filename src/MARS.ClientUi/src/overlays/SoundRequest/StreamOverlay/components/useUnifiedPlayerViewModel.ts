import { useShallow } from "zustand/react/shallow";

import type { PlayerState, QueueItem } from "@/shared/api";
import { PlayerStateVideoStateEnum } from "@/shared/api";

import { useIsPrimaryPlayer } from "./PrimaryPlayerContext";
import { useStreamOverlayStore } from "../store/useStreamOverlayStore";

interface UseUnifiedPlayerViewModelResult {
  currentTrack: NonNullable<QueueItem["track"]>;
  queueItemId?: string;
  playerState: PlayerState;
  isMainPlayer: boolean;
  localVolume: number;
  videoState: PlayerStateVideoStateEnum;
}

export function useUnifiedPlayerViewModel(): UseUnifiedPlayerViewModelResult {
  const isMainPlayer = useIsPrimaryPlayer();
  const { playerStateFromStore, localVolume } = useStreamOverlayStore(
    useShallow(state => ({
      playerStateFromStore: state.playerState,
      localVolume: state.localVolume,
    }))
  );

  const currentQueueItem = playerStateFromStore?.currentQueueItem;
  const queueItemId = currentQueueItem?.id;
  const currentTrack = currentQueueItem?.track as NonNullable<
    QueueItem["track"]
  >;

  const playerState =
    playerStateFromStore ??
    ({
      state: "Paused",
      volume: 100,
      isMuted: false,
      videoState: PlayerStateVideoStateEnum.Video,
    } as PlayerState);

  const videoState =
    playerStateFromStore?.videoState ?? PlayerStateVideoStateEnum.Video;

  return {
    currentTrack,
    queueItemId,
    playerState,
    isMainPlayer,
    localVolume,
    videoState,
  };
}
