import { Button } from "antd";
import { SkipBack } from "lucide-react";
import { memo, useCallback } from "react";
import { useShallow } from "zustand/react/shallow";

import { usePlayerStore } from "../../../stores/usePlayerStore";
import styles from "../../SoundRequestPlayerClassic.module.scss";

function PreviousButtonComponent() {
  const { loading, actions, isBrowserTrack } = usePlayerStore(
    useShallow(state => ({
      loading: state.loading,
      actions: state.actions,
      isBrowserTrack:
        Boolean(state.playerState?.browserTrack) &&
        !state.playerState?.currentQueueItem,
    }))
  );

  const handleClick = useCallback(() => {
    if (actions?.handlePlayPrevious) {
      actions.handlePlayPrevious();
    }
  }, [actions]);

  return (
    <Button
      type="default"
      className={styles.tbBtn}
      onClick={handleClick}
      disabled={loading || !actions || isBrowserTrack}
      title="Предыдущий трек"
      data-testid="button-previous"
    >
      <SkipBack />
    </Button>
  );
}

export const PreviousButton = memo(PreviousButtonComponent);
