import { ArrowDown, ArrowUp, Music, Play, Trash2 } from "lucide-react";
import { memo } from "react";

import type { QueueItem } from "@/shared/api";

import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { useQueueWaitLabels } from "../../hooks";
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./SoundRequestPlayerBento.module.scss";

interface BentoQueueRowsProperties {
  items: QueueItem[];
  deletingId: string | null;
  playingNowId: string | null;
  onDelete: (queueItemId: string) => void;
  onPlayNow: (queueItemId: string) => void;
  onMoveUp: (queueItemId: string) => void;
  onMoveDown: (queueItemId: string) => void;
}

function BentoQueueRowsComponent({
  items,
  deletingId,
  playingNowId,
  onDelete,
  onPlayNow,
  onMoveUp,
  onMoveDown,
}: BentoQueueRowsProperties) {
  const waitFor = useQueueWaitLabels();
  if (items.length === 0) {
    return <p className={styles.tileEmpty}>Очередь пуста.</p>;
  }

  return (
    <ul className={styles.queueList}>
      {items.map((item, index) => {
        const track = item.track;

        return (
          <li
            key={item.id}
            className={styles.queueRow}
            data-testid={`bento-row-${item.id}`}
          >
            <span className={styles.queuePlace}>
              {String(index + 1).padStart(2, "0")}
            </span>

            <span className={styles.queueCover}>
              {track?.artworkUrl ? (
                <img src={track.artworkUrl} alt="" />
              ) : (
                <Music size={14} aria-hidden="true" />
              )}
            </span>

            <span className={styles.queueBody}>
              <span className={styles.queueName}>{track?.trackName}</span>
              <span className={styles.queueMetaLine}>
                <span className={styles.queueMeta}>
                  {getAuthorsString(track?.authors)} ·{" "}
                  {formatDuration(track?.duration ?? "PT0S")}
                </span>
                <TrackPlatformBadge
                  track={track}
                  className={styles.platformBadge}
                />
              </span>
            </span>

            <span className={styles.queueRequester}>
              <RequesterInline
                displayName={item.requestedByDisplayName}
                twitchId={item.requestedByTwitchId}
                waitLabel={waitFor(item)}
              />
            </span>

            <span className={styles.queueActions}>
              <button
                type="button"
                className={styles.rowButton}
                onClick={() => onMoveUp(item.id)}
                aria-label={`Поднять «${track?.trackName}» в очереди`}
                title="Выше"
              >
                <ArrowUp size={14} aria-hidden="true" />
              </button>
              <button
                type="button"
                className={styles.rowButton}
                onClick={() => onMoveDown(item.id)}
                aria-label={`Опустить «${track?.trackName}» в очереди`}
                title="Ниже"
              >
                <ArrowDown size={14} aria-hidden="true" />
              </button>
              <button
                type="button"
                className={styles.rowButton}
                onClick={() => onPlayNow(item.id)}
                disabled={playingNowId === item.id}
                aria-label={`Запустить «${track?.trackName}» сейчас`}
                title="Играть сейчас"
              >
                <Play size={14} aria-hidden="true" />
              </button>
              <button
                type="button"
                className={`${styles.rowButton} ${styles.rowButtonDanger}`}
                onClick={() => onDelete(item.id)}
                disabled={deletingId === item.id}
                aria-label={`Убрать «${track?.trackName}» из очереди`}
                title="Убрать из очереди"
              >
                <Trash2 size={14} aria-hidden="true" />
              </button>
            </span>
          </li>
        );
      })}
    </ul>
  );
}

export const BentoQueueRows = memo(BentoQueueRowsComponent);
