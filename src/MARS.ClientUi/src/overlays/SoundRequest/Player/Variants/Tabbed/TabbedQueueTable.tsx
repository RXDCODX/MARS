import { ArrowDown, ArrowUp, Music, Play, Trash2 } from "lucide-react";
import { memo } from "react";

import type { QueueItem } from "@/shared/api";

import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { useQueueWaitLabels } from "../../hooks";
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./SoundRequestPlayerTabbed.module.scss";

interface TabbedQueueTableProperties {
  items: QueueItem[];
  formatRequestTime: (value: string) => string;
  deletingId: string | null;
  playingNowId: string | null;
  onDelete: (queueItemId: string) => void;
  onPlayNow: (queueItemId: string) => void;
  onMoveUp: (queueItemId: string) => void;
  onMoveDown: (queueItemId: string) => void;
}

function TabbedQueueTableComponent({
  items,
  formatRequestTime,
  deletingId,
  playingNowId,
  onDelete,
  onPlayNow,
  onMoveUp,
  onMoveDown,
}: TabbedQueueTableProperties) {
  const waitFor = useQueueWaitLabels();
  if (items.length === 0) {
    return (
      <p className={styles.emptyNote}>
        Очередь пуста — заказы зрителей появятся здесь.
      </p>
    );
  }

  return (
    <div className={styles.tableWrap}>
      <table className={styles.table}>
        <caption className={styles.srOnly}>Очередь запросов</caption>
        <thead>
          <tr>
            <th scope="col" className={styles.colIndex}>
              №
            </th>
            <th scope="col">Трек</th>
            <th scope="col" className={styles.colRequester}>
              Заказчик
            </th>
            <th scope="col" className={styles.colRequested}>
              Заказан
            </th>
            <th scope="col" className={styles.colDuration}>
              Длина
            </th>
            <th scope="col" className={styles.colActions}>
              <span className={styles.srOnly}>Действия</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {items.map((item, index) => {
            const track = item.track;

            return (
              <tr
                key={item.id}
                className={styles.row}
                data-testid={`tabbed-row-${item.id}`}
              >
                <td className={styles.colIndex}>{index + 1}</td>
                <td>
                  <div className={styles.trackCell}>
                    <span className={styles.cover}>
                      {track?.artworkUrl ? (
                        <img src={track.artworkUrl} alt="" />
                      ) : (
                        <Music size={16} aria-hidden="true" />
                      )}
                    </span>
                    <span className={styles.trackText}>
                      <span className={styles.trackName}>
                        {track?.trackName}
                      </span>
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
                  <span className={styles.requesterChip}>
                    <RequesterInline
                      displayName={item.requestedByDisplayName}
                      twitchId={item.requestedByTwitchId}
                      waitLabel={waitFor(item)}
                    />
                  </span>
                </td>
                <td className={styles.colRequested}>
                  {formatRequestTime(item.requestedAt)}
                </td>
                <td className={styles.colDuration}>
                  {formatDuration(track?.duration ?? "PT0S")}
                </td>
                <td className={styles.colActions}>
                  <div className={styles.rowActions}>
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
                    <button
                      type="button"
                      className={styles.rowButton}
                      onClick={() => onPlayNow(item.id)}
                      disabled={playingNowId === item.id}
                      aria-label={`Запустить «${track?.trackName}» сейчас`}
                      title="Играть сейчас"
                    >
                      <Play size={15} aria-hidden="true" />
                    </button>
                    <button
                      type="button"
                      className={`${styles.rowButton} ${styles.rowButtonDanger}`}
                      onClick={() => onDelete(item.id)}
                      disabled={deletingId === item.id}
                      aria-label={`Убрать «${track?.trackName}» из очереди`}
                      title="Убрать из очереди"
                    >
                      <Trash2 size={15} aria-hidden="true" />
                    </button>
                  </div>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

export const TabbedQueueTable = memo(TabbedQueueTableComponent);
