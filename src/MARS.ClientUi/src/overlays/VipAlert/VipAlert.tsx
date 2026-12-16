import { useCallback, useEffect, useReducer, useRef, useState } from "react";

import { readBranch } from "@/shared/api/realtime/overlayPayload";
import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
import Announce from "@/shared/utils/Announce/Announce";

import videoSource from "./assets/2trai.mp4";
import { findCueAtTime, formatCueLines, VIP_SUBTITLES } from "./subtitles";
import styles from "./VipAlert.module.scss";

interface VipAlertItem {
  displayName: string;
}

interface VipAlertState {
  current: VipAlertItem | undefined;
  queue: VipAlertItem[];
}

interface VisibleCaption {
  item: VipAlertItem;
  lines: string[];
}

type VipAlertAction =
  | { type: "enqueue"; item: VipAlertItem }
  | { type: "finish" };

const initialState: VipAlertState = { current: undefined, queue: [] };

function vipAlertReducer(
  state: VipAlertState,
  action: VipAlertAction
): VipAlertState {
  switch (action.type) {
    case "enqueue": {
      if (state.current === undefined) {
        return { current: action.item, queue: state.queue };
      }

      return { current: state.current, queue: [...state.queue, action.item] };
    }

    case "finish": {
      if (state.queue.length === 0) {
        return state.current === undefined
          ? state
          : { current: undefined, queue: [] };
      }

      return {
        current: state.queue[0],
        queue: state.queue.slice(1),
      };
    }
  }
}

function areLinesEqual(left: string[], right: string[]): boolean {
  return (
    left.length === right.length &&
    left.every((line, index) => line === right[index])
  );
}

export default function VipAlert() {
  const [state, dispatch] = useReducer(vipAlertReducer, initialState);
  const [caption, setCaption] = useState<VisibleCaption | undefined>();
  const [announced, setAnnounced] = useState(false);
  const videoReference = useRef<HTMLVideoElement | null>(null);
  const current = state.current;

  const handleVipAlert = useCallback((payload: unknown) => {
    const branch = readBranch(payload);
    const displayName = branch?.displayName;

    if (typeof displayName !== "string" || displayName.trim().length === 0) {
      return;
    }

    dispatch({ type: "enqueue", item: { displayName } });
  }, []);

  const handleVideoEnded = useCallback(() => {
    dispatch({ type: "finish" });
  }, []);

  useOverlayEvent("VipAlert", handleVipAlert);

  useEffect(() => {
    const video = videoReference.current;

    if (!current || !video) {
      return;
    }

    let frameId: number | undefined;
    let isCancelled = false;

    video.muted = false;
    video.volume = 1;
    video.currentTime = 0;

    const startPlayback = async () => {
      try {
        await video.play();
      } catch {
        if (isCancelled) {
          return;
        }

        video.muted = true;

        try {
          await video.play();
        } catch {
          if (!isCancelled) {
            dispatch({ type: "finish" });
          }
        }
      }
    };

    void startPlayback();

    const updateCaption = () => {
      const cue = findCueAtTime(VIP_SUBTITLES, video.currentTime * 1000);
      const nextLines = cue ? formatCueLines(cue, current.displayName) : [];

      setCaption(previous => {
        if (nextLines.length === 0) {
          return previous?.item === current ? undefined : previous;
        }

        if (
          previous?.item === current &&
          areLinesEqual(previous.lines, nextLines)
        ) {
          return previous;
        }

        return { item: current, lines: nextLines };
      });
    };

    const tick = () => {
      updateCaption();
      frameId = requestAnimationFrame(tick);
    };

    if (typeof requestAnimationFrame === "function") {
      frameId = requestAnimationFrame(tick);
    }

    video.addEventListener("timeupdate", updateCaption);
    video.addEventListener("seeked", updateCaption);

    return () => {
      isCancelled = true;
      video.pause();
      video.removeEventListener("timeupdate", updateCaption);
      video.removeEventListener("seeked", updateCaption);

      if (frameId !== undefined && typeof cancelAnimationFrame === "function") {
        cancelAnimationFrame(frameId);
      }
    };
  }, [current]);

  const captionLines =
    current && caption?.item === current ? caption.lines : [];

  return (
    <>
      {!announced && (
        <Announce title="VipAlert" callback={() => setAnnounced(true)} />
      )}
      <div
        className={`${styles.overlay} ${current ? styles.active : ""}`}
        data-testid="obs-vip-alert"
        aria-hidden={current === undefined}
      >
        <div className={styles.stage}>
          <video
            ref={videoReference}
            className={styles.video}
            src={videoSource}
            preload="auto"
            playsInline
            onEnded={handleVideoEnded}
            onError={handleVideoEnded}
            data-testid="vip-alert-video"
          />
          {captionLines.length > 0 && (
            <div className={styles.captions} data-testid="vip-alert-captions">
              {captionLines.map((line, index) => (
                <span className={styles.captionLine} key={index}>
                  {line}
                </span>
              ))}
            </div>
          )}
        </div>
      </div>
    </>
  );
}
