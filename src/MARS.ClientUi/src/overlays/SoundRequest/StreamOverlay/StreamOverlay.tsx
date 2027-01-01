import { useCallback, useEffect } from "react";

import { PlayerStateVideoStateEnum } from "@/shared/api";

import { CommandCarousel, InfoBar } from "./components";
import { PrimaryPlayerContext } from "./components/PrimaryPlayerContext";
import { useStreamOverlayStore } from "./store/useStreamOverlayStore";
import styles from "./StreamOverlay.module.scss";
import { StreamOverlayHost } from "./variants";

interface Properties {
  isPrimary?: boolean;
  className?: string;
}

export function StreamOverlay({ className, isPrimary = false }: Properties) {
  const isMainPlayer = isPrimary;

  const currentQueueItem = useStreamOverlayStore(
    state => state.playerState?.currentQueueItem ?? null
  );
  const browserTrack = useStreamOverlayStore(
    state => state.playerState?.browserTrack ?? null
  );
  const hasBrowserTrack = Boolean(browserTrack) && !currentQueueItem;
  const videoState = useStreamOverlayStore(
    state => state.playerState?.videoState
  );
  const isVideoMode = videoState === PlayerStateVideoStateEnum.Video;
  const isAudioOnly = videoState === PlayerStateVideoStateEnum.AudioOnly;
  const hasUserInteracted = useStreamOverlayStore(
    state => state.hasUserInteracted
  );

  useEffect(() => {
    void useStreamOverlayStore.getState().init(import.meta.env.PROD);

    return () => {
      void useStreamOverlayStore.getState().dispose();
    };
  }, []);

  useEffect(() => {
    useStreamOverlayStore.getState().setIsMainPlayerContext(isMainPlayer);
  }, [isMainPlayer]);

  const handleUserInteraction = useCallback(() => {
    useStreamOverlayStore.getState().markUserInteraction();
  }, []);

  useEffect(() => {
    if (import.meta.env.PROD) {
      return;
    }

    if (hasUserInteracted) {
      return;
    }

    document.addEventListener("click", handleUserInteraction, { once: true });
    document.addEventListener("touchstart", handleUserInteraction, {
      once: true,
      passive: true,
    });

    return () => {
      document.removeEventListener("click", handleUserInteraction);
      document.removeEventListener("touchstart", handleUserInteraction);
    };
  }, [handleUserInteraction, hasUserInteracted]);

  if (!currentQueueItem && !hasBrowserTrack) {
    if (isAudioOnly) {
      return (
        <div
          className={styles.container}
          style={{ padding: 0 }}
          data-testid="obs-video-screen-empty"
        />
      );
    }

    if (isVideoMode) {
      return (
        <div
          className={styles.container}
          style={{ padding: 0 }}
          data-testid="obs-video-screen-commands"
        >
          <div className={styles.fullScreenCarousel}>
            <CommandCarousel />
          </div>
        </div>
      );
    }

    return (
      <div
        className={styles.container}
        style={{ padding: 0 }}
        data-testid="obs-video-screen-empty"
      >
        <div className={styles.emptyState}>
          <InfoBar />
        </div>
      </div>
    );
  }

  return (
    <div
      className={[styles.container, className].filter(Boolean).join(" ")}
      style={{ padding: 0 }}
      data-testid="obs-video-screen"
    >
      <PrimaryPlayerContext.Provider value={isMainPlayer}>
        <StreamOverlayHost />
      </PrimaryPlayerContext.Provider>
    </div>
  );
}
