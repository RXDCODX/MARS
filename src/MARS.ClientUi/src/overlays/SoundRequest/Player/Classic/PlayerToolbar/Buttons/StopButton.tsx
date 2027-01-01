import { Button } from "antd";
import { Square } from "lucide-react";
import { memo, useCallback } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateStateEnum } from "@/shared/api";

import { usePlayerStore } from "../../../stores/usePlayerStore";
import styles from "../../SoundRequestPlayerClassic.module.scss";

function StopButtonComponent() {
  const { isStopped, loading, actions, isBrowserTrack } = usePlayerStore(
    useShallow(state => ({
      isStopped: state.playerState?.state === PlayerStateStateEnum.Stopped,
      loading: state.loading,
      actions: state.actions,
      isBrowserTrack:
        Boolean(state.playerState?.browserTrack) &&
        !state.playerState?.currentQueueItem,
    }))
  );

  const handleClick = useCallback(() => {
    if (actions?.handleStop) {
      actions.handleStop();
    }
  }, [actions]);

  return (
    <Button
      type="default"
      className={`${styles.tbBtn} ${isStopped && !isBrowserTrack ? styles.stopped : ""}`}
      onClick={handleClick}
      disabled={loading || !actions || isBrowserTrack}
      title="Стоп"
      data-testid="button-stop"
    >
      <Square />
    </Button>
  );
}

export const StopButton = memo(StopButtonComponent);
