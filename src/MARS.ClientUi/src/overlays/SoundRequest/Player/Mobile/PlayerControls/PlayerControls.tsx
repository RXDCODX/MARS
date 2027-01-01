import { Button, Flex } from "antd";
import { Pause, Play, SkipForward, Square } from "lucide-react";
import { memo, useCallback } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateStateEnum } from "@/shared/api";

import { usePlayerStore } from "../../stores/usePlayerStore";

function PlayerControlsComponent() {
  const { isPlaying, isStopped, loading, actions, isBrowserTrack } =
    usePlayerStore(
      useShallow(state => ({
        isPlaying: state.playerState?.state === PlayerStateStateEnum.Playing,
        isStopped: state.playerState?.state === PlayerStateStateEnum.Stopped,
        loading: state.loading,
        actions: state.actions,
        isBrowserTrack:
          Boolean(state.playerState?.browserTrack) &&
          !state.playerState?.currentQueueItem,
      }))
    );
  const controlsDisabled = loading || !actions || isBrowserTrack;

  const handleTogglePlayPause = useCallback(() => {
    if (actions?.handleTogglePlayPause) {
      actions.handleTogglePlayPause();
    }
  }, [actions]);

  const handleStop = useCallback(() => {
    if (actions?.handleStop) {
      actions.handleStop();
    }
  }, [actions]);

  const handleSkip = useCallback(() => {
    if (actions?.handleSkip) {
      actions.handleSkip();
    }
  }, [actions]);

  return (
    <Flex
      gap={8}
      style={{ width: "100%" }}
      data-testid="player-controls-mobile"
    >
      <Button
        onClick={handleTogglePlayPause}
        disabled={controlsDisabled}
        type={isPlaying || isBrowserTrack ? "default" : "primary"}
        size="large"
        style={{ flex: 1, height: 50 }}
        title={isPlaying || isBrowserTrack ? "Пауза" : "Воспроизвести"}
      >
        {isPlaying || isBrowserTrack ? <Pause size={20} /> : <Play size={20} />}
      </Button>
      <Button
        onClick={handleStop}
        disabled={controlsDisabled}
        type="default"
        size="large"
        danger={isStopped && !isBrowserTrack}
        style={{ flex: 1, height: 50 }}
        title="Стоп"
      >
        <Square size={20} />
      </Button>
      <Button
        onClick={handleSkip}
        disabled={controlsDisabled}
        type="primary"
        size="large"
        style={{ flex: 1, height: 50 }}
        title="Пропустить трек"
      >
        <SkipForward size={20} />
      </Button>
    </Flex>
  );
}

export const PlayerControls = memo(PlayerControlsComponent);
