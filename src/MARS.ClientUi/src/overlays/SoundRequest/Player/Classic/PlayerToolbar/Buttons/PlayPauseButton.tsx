import { Button } from "antd";
import { Pause, Play } from "lucide-react";
import { memo, useCallback } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateStateEnum } from "@/shared/api";

import { usePlayerStore } from "../../../stores/usePlayerStore";
import styles from "../../SoundRequestPlayerClassic.module.scss";

function PlayPauseButtonComponent() {
  const { isPlaying, loading, actions, isBrowserTrack } = usePlayerStore(
    useShallow(state => ({
      isPlaying: state.playerState?.state === PlayerStateStateEnum.Playing,
      loading: state.loading,
      actions: state.actions,
      isBrowserTrack:
        Boolean(state.playerState?.browserTrack) &&
        !state.playerState?.currentQueueItem,
    }))
  );

  const handleClick = useCallback(() => {
    if (actions?.handleTogglePlayPause) {
      actions.handleTogglePlayPause();
    }
  }, [actions]);

  return (
    <Button
      type={isPlaying || isBrowserTrack ? "default" : "primary"}
      danger={isPlaying || isBrowserTrack}
      className={styles.tbBtn}
      onClick={handleClick}
      disabled={loading || !actions || isBrowserTrack}
      title={
        isBrowserTrack
          ? "Управление треком браузера недоступно"
          : isPlaying
            ? "Пауза"
            : "Воспроизвести"
      }
      data-testid="button-play-pause"
    >
      {isPlaying || isBrowserTrack ? <Pause /> : <Play />}
    </Button>
  );
}

export const PlayPauseButton = memo(PlayPauseButtonComponent);
