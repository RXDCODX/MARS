import { ArrowDown, ArrowUp, Music, Play, Trash2 } from "lucide-react";
import { memo } from "react";

import type { QueueItem } from "@/shared/api";

import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { useQueueWaitLabels } from "../../hooks";
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./SoundRequestPlayerRail.module.scss";

interface RailQueueRowProperties {
  item: QueueItem;
  position: number;
  isHistory?: boolean;
  isDeleting?: boolean;
  isPlayNowPending?: boolean;
  onDelete: (queueItemId: string) => void;
  onPlayNow: (queueItemId: string) => void;
  onMoveUp: (queueItemId: string) => void;
  onMoveDown: (queueItemId: string) => void;
}

function RailQueueRowComponent({
  item,
  position,
  isHistory = false,
  isDeleting = false,
  isPlayNowPending = false,
  onDelete,
  onPlayNow,
  onMoveUp,
  onMoveDown,
}: RailQueueRowProperties) {
  const waitFor = useQueueWaitLabels();
  const track = item.track;

  return (
    <tr className={styles.row} data-testid={`rail-row-${item.id}`}>
      <td className={styles.colIndex}>
        <span className={styles.place}>{position}</span>
      </td>
      <td>
        <div className={styles.trackCell}>
          <span className={styles.rowCover}>
            {track?.artworkUrl ? (
              <img src={track.artworkUrl} alt="" />
            ) : (
              <Music size={16} aria-hidden="true" />
            )}
          </span>
          <span className={styles.trackText}>
            <span className={styles.trackName}>{track?.trackName}</span>
            <span className={styles.trackMetaLine}>
              <span className={styles.trackAuthor}>
                {getAuthorsString(track?.authors)}
              </span>
              <TrackPlatformBadge
                track={track}
                className={styles.platformBadge}
              />
            </span>
          </span>
        </div>
      </td>
      <td className={styles.colRequester}>
        <span className={styles.requester}>
          <RequesterInline
            displayName={item.requestedByDisplayName}
            twitchId={item.requestedByTwitchId}
            waitLabel={waitFor(item)}
          />
        </span>
      </td>
      <td className={styles.colDuration}>
        {formatDuration(track?.duration ?? "PT0S")}
      </td>
      <td className={styles.colActions}>
        <div className={styles.rowActions}>
          {!isHistory && (
            <>
              <button
                type="button"
                className={styles.rowButton}
                onClick={() => onMoveUp(item.id)}
                aria-label={`Поднять «${track?.trackName}» в очереди`}
                title="Выше"
              >
                <ArrowUp size={15} aria-hidden="true" />
              </button>
              <button
                type="button"
                className={styles.rowButton}
                onClick={() => onMoveDown(item.id)}
                aria-label={`Опустить «${track?.trackName}» в очереди`}
                title="Ниже"
              >
                <ArrowDown size={15} aria-hidden="true" />
              </button>
            </>
          )}
          <button
            type="button"
            className={styles.rowButton}
            onClick={() => onPlayNow(item.id)}
            disabled={isPlayNowPending}
            aria-label={`Запустить «${track?.trackName}» сейчас`}
            title="Играть сейчас"
          >
            <Play size={15} aria-hidden="true" />
          </button>
          {!isHistory && (
            <button
              type="button"
              className={`${styles.rowButton} ${styles.rowButtonDanger}`}
              onClick={() => onDelete(item.id)}
              disabled={isDeleting}
              aria-label={`Убрать «${track?.trackName}» из очереди`}
              title="Убрать из очереди"
            >
              <Trash2 size={15} aria-hidden="true" />
            </button>
          )}
        </div>
      </td>
    </tr>
  );
}

export const RailQueueRow = memo(RailQueueRowComponent);
