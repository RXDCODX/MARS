import { ArrowDown, ArrowUp, Music, Play, Trash2 } from "lucide-react";
import { memo } from "react";

import type { QueueItem } from "@/shared/api";

import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { useQueueWaitLabels } from "../../hooks";
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./SoundRequestPlayerHud.module.scss";

interface HudQueueStreamProperties {
  items: QueueItem[];
  deletingId: string | null;
  playingNowId: string | null;
  onDelete: (queueItemId: string) => void;
  onPlayNow: (queueItemId: string) => void;
  onMoveUp: (queueItemId: string) => void;
  onMoveDown: (queueItemId: string) => void;
}

function HudQueueStreamComponent({
  items,
  deletingId,
  playingNowId,
  onDelete,
  onPlayNow,
  onMoveUp,
  onMoveDown,
}: HudQueueStreamProperties) {
  const waitFor = useQueueWaitLabels();
  if (items.length === 0) {
    return (
      <p className={styles.streamEmpty}>ПОТОК ПУСТ // заказы не поступали</p>
    );
  }

  return (
    <ul className={styles.streamList}>
      {items.map((item, index) => {
        const track = item.track;

        return (
          <li
            key={item.id}
            className={styles.streamRow}
            data-testid={`hud-row-${item.id}`}
          >
            <span className={styles.streamIndex}>
              {String(index + 1).padStart(2, "0")}
            </span>

            <span className={styles.streamCover}>
              {track?.artworkUrl ? (
                <img src={track.artworkUrl} alt="" />
              ) : (
                <Music size={13} aria-hidden="true" />
              )}
            </span>

            <span className={styles.streamBody}>
              <span className={styles.streamName}>{track?.trackName}</span>
              <span className={styles.streamMeta}>
                <span className={styles.streamMetaText}>
                  {getAuthorsString(track?.authors)} ·{" "}
                  <RequesterInline
                    displayName={item.requestedByDisplayName}
                    twitchId={item.requestedByTwitchId}
                    waitLabel={waitFor(item)}
                    avatarSize="1.15em"
                  />
                </span>
                <TrackPlatformBadge
                  track={track}
                  className={styles.platformBadge}
                />
              </span>
            </span>

            <span className={styles.streamDuration}>
              {formatDuration(track?.duration ?? "PT0S")}
            </span>

            <span className={styles.streamActions}>
              <button
                type="button"
                className={styles.streamButton}
                onClick={() => onMoveUp(item.id)}
                aria-label={`Поднять «${track?.trackName}» в очереди`}
                title="Выше"
              >
                <ArrowUp size={13} aria-hidden="true" />
              </button>
              <button
                type="button"
                className={styles.streamButton}
                onClick={() => onMoveDown(item.id)}
                aria-label={`Опустить «${track?.trackName}» в очереди`}
                title="Ниже"
              >
                <ArrowDown size={13} aria-hidden="true" />
              </button>
              <button
                type="button"
                className={styles.streamButton}
                onClick={() => onPlayNow(item.id)}
                disabled={playingNowId === item.id}
                aria-label={`Запустить «${track?.trackName}» сейчас`}
                title="Играть сейчас"
              >
                <Play size={13} aria-hidden="true" />
              </button>
              <button
                type="button"
                className={`${styles.streamButton} ${styles.streamButtonDanger}`}
                onClick={() => onDelete(item.id)}
                disabled={deletingId === item.id}
                aria-label={`Убрать «${track?.trackName}» из очереди`}
                title="Убрать из очереди"
              >
                <Trash2 size={13} aria-hidden="true" />
              </button>
            </span>
          </li>
        );
      })}
    </ul>
  );
}

export const HudQueueStream = memo(HudQueueStreamComponent);
