import { ArrowDown, ArrowUp, Music, Play, Trash2 } from "lucide-react";
import { memo } from "react";

import type { QueueItem } from "@/shared/api";

import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { useQueueWaitLabels } from "../../hooks";
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./SoundRequestPlayerDeck.module.scss";

interface DeckCueListProperties {
  items: QueueItem[];
  deletingId: string | null;
  playingNowId: string | null;
  onDelete: (queueItemId: string) => void;
  onPlayNow: (queueItemId: string) => void;
  onMoveUp: (queueItemId: string) => void;
  onMoveDown: (queueItemId: string) => void;
}

function DeckCueListComponent({
  items,
  deletingId,
  playingNowId,
  onDelete,
  onPlayNow,
  onMoveUp,
  onMoveDown,
}: DeckCueListProperties) {
  const waitFor = useQueueWaitLabels();
  return (
    <section className={styles.cueList} aria-label="Очередь">
      <header className={styles.cueHeader}>
        <h2 className={styles.cueHeading}>CUE LIST</h2>
        <span className={styles.cueCount}>
          {String(items.length).padStart(2, "0")} IN QUEUE
        </span>
      </header>

      {items.length === 0 ? (
        <p className={styles.cueEmpty}>
          Очередь пуста — заказы появятся здесь.
        </p>
      ) : (
        <ol className={styles.cueRows}>
          {items.map((item, index) => {
            const track = item.track;

            return (
              <li
                key={item.id}
                className={styles.cueRow}
                data-testid={`deck-row-${item.id}`}
              >
                <span className={styles.cueIndex}>
                  {String(index + 1).padStart(2, "0")}
                </span>

                <span className={styles.cueCover}>
                  {track?.artworkUrl ? (
                    <img src={track.artworkUrl} alt="" />
                  ) : (
                    <Music size={14} aria-hidden="true" />
                  )}
                </span>

                <span className={styles.cueBody}>
                  <span className={styles.cueName}>{track?.trackName}</span>
                  <span className={styles.cueAuthor}>
                    {getAuthorsString(track?.authors)}
                  </span>
                  <TrackPlatformBadge
                    track={track}
                    className={styles.platformBadge}
                  />
                </span>

                <span className={styles.cueRequester}>
                  <RequesterInline
                    displayName={item.requestedByDisplayName}
                    twitchId={item.requestedByTwitchId}
                    waitLabel={waitFor(item)}
                  />
                </span>

                <span className={styles.cueDuration}>
                  {formatDuration(track?.duration ?? "PT0S")}
                </span>

                <span className={styles.cueActions}>
                  <button
                    type="button"
                    className={styles.cueIconButton}
                    onClick={() => onMoveUp(item.id)}
                    aria-label={`Поднять «${track?.trackName}» в очереди`}
                    title="Выше"
                  >
                    <ArrowUp size={14} aria-hidden="true" />
                  </button>
                  <button
                    type="button"
                    className={styles.cueIconButton}
                    onClick={() => onMoveDown(item.id)}
                    aria-label={`Опустить «${track?.trackName}» в очереди`}
                    title="Ниже"
                  >
                    <ArrowDown size={14} aria-hidden="true" />
                  </button>
                  <button
                    type="button"
                    className={styles.cueIconButton}
                    onClick={() => onPlayNow(item.id)}
                    disabled={playingNowId === item.id}
                    aria-label={`Запустить «${track?.trackName}» сейчас`}
                    title="Играть сейчас"
                  >
                    <Play size={14} aria-hidden="true" />
                  </button>
                  <button
                    type="button"
                    className={`${styles.cueIconButton} ${styles.cueIconDanger}`}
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
        </ol>
      )}
    </section>
  );
}

export const DeckCueList = memo(DeckCueListComponent);
