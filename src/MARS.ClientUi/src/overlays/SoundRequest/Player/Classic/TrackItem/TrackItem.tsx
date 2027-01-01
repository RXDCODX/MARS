import { useSortable } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { Move, Play, X } from "lucide-react";
import { memo, useCallback } from "react";

import { BaseTrackInfo } from "@/shared/api";

import { BrowserTrackBadge } from "../../../shared";
import type { BrowserTrackViewModel } from "../../../shared";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { formatDuration } from "../../utils";
import styles from "../SoundRequestPlayerClassic.module.scss";

interface TrackItemProperties {
  track: BaseTrackInfo;
  browserTrackView?: BrowserTrackViewModel | null;
  queueItemId?: string;
  isCurrent?: boolean;
  isPlaying?: boolean;
  isHistory?: boolean;
  onMouseEnter?: () => void;
  onMouseLeave?: () => void;
  onPlayNow?: (queueItemId: string) => void;
  onDelete?: (queueItemId: string) => void;
  onMoveUp?: (queueItemId: string) => void;
  onMoveDown?: (queueItemId: string) => void;
  onDropTo?: (targetQueueItemId: string, sourceQueueItemId: string) => void;
  onNativeDragEnter?: (queueItemId: string) => void;
  onNativeDragOver?: (queueItemId: string) => void;
  onNativeDragLeave?: (queueItemId: string) => void;
  showInsertAbove?: boolean;
  isPlayNowPending?: boolean;
}

function TrackItemComponent({
  track,
  browserTrackView = null,
  queueItemId,
  isCurrent = false,
  isPlaying = false,
  isHistory = false,
  onMouseEnter,
  onMouseLeave,
  onPlayNow,
  onDelete,
  isPlayNowPending = false,
  onMoveUp,
  onMoveDown,
  onNativeDragOver,
  showInsertAbove = false,
}: TrackItemProperties) {
  const showPlayingIndicator = isCurrent && isPlaying;
  const isQueueItem = Boolean(queueItemId) && !isCurrent && !isHistory;
  const canPlayNow = Boolean(queueItemId) && !isCurrent && Boolean(onPlayNow);

  const aa = useSortable({
    id: queueItemId ?? "non-sortable",
    disabled: !isQueueItem,
  });

  // dnd-kit sortable
  const sortable = isQueueItem ? aa : null;
  const setNodeReference = sortable ? sortable.setNodeRef : aa.setNodeRef;
  const transform = sortable ? sortable.transform : undefined;
  const transition = sortable ? sortable.transition : undefined;
  const isDragging = sortable ? sortable.isDragging : false;
  const attributes = sortable ? sortable.attributes : undefined;
  const listeners = sortable ? sortable.listeners : undefined;

  const handlePlayNow = useCallback(
    (e: React.MouseEvent) => {
      e.stopPropagation();
      if (queueItemId && onPlayNow) {
        onPlayNow(queueItemId);
      }
    },
    [queueItemId, onPlayNow]
  );

  const handleDelete = useCallback(
    (e: React.MouseEvent) => {
      e.stopPropagation();
      if (queueItemId && onDelete) {
        onDelete(queueItemId);
      }
    },
    [queueItemId, onDelete]
  );

  if (queueItemId && onNativeDragOver) onNativeDragOver(queueItemId);

  // we no longer use native drag handlers when using dnd-kit; keep callbacks for fallback

  const style: React.CSSProperties = {};
  if (transform) {
    style.transform = CSS.Transform.toString(transform) || undefined;
  }
  if (transition) {
    style.transition = transition;
  }

  return (
    <div
      ref={setNodeReference}
      className={`${styles.item} ${isCurrent ? `${styles.sticky} ${styles.current}` : ""} ${isHistory ? styles.historyItem : ""} ${isDragging ? "dragging" : ""}`}
      data-track-id={track.id}
      data-testid={`track-item-${track.id}`}
      onMouseEnter={onMouseEnter}
      onMouseLeave={onMouseLeave}
      key={track.id}
      tabIndex={queueItemId ? 0 : -1}
      onKeyDown={e => {
        if (!queueItemId) return;
        if (e.key === "ArrowUp") {
          e.preventDefault();
          if (onMoveUp) onMoveUp(queueItemId);
        } else if (e.key === "ArrowDown") {
          e.preventDefault();
          if (onMoveDown) onMoveDown(queueItemId);
        }
      }}
      style={style}
    >
      {showInsertAbove && <div className={styles.insertIndicator} />}

      <div
        className={`${styles.thumb} ${showPlayingIndicator ? styles.thumbPlaying : ""}`}
      >
        {track.artworkUrl ? (
          <img src={track.artworkUrl} alt="" />
        ) : (
          <div className={styles.thumbPlaceholder} />
        )}
        {showPlayingIndicator && (
          <div className={styles.playingOverlay}>
            <div className={styles.playingIndicator}>
              <span className={styles.equalizer}>
                <span className={styles.bar}></span>
                <span className={styles.bar}></span>
                <span className={styles.bar}></span>
              </span>
            </div>
          </div>
        )}
      </div>
      <div className={styles.itemBody}>
        <div className={styles.itemTitle}>
          <span className={styles.trackName}>{track.trackName}</span>
          {(browserTrackView ||
            (track.authors && track.authors.length > 0)) && (
            <span className={styles.itemAuthors}>
              {browserTrackView
                ? browserTrackView.subtitle
                : track.authors?.join(", ")}
            </span>
          )}
        </div>
        <div className={styles.itemMeta}>
          {track.url ? (
            <a
              href={track.url}
              target="_blank"
              rel="noreferrer"
              className={styles.itemLink}
              title={track.url}
            >
              {track.url}
            </a>
          ) : null}
          {browserTrackView ? (
            <BrowserTrackBadge
              view={browserTrackView}
              className={styles.platformBadge}
            />
          ) : (
            <TrackPlatformBadge
              track={track}
              className={styles.platformBadge}
            />
          )}
          <span className={styles.itemDuration}>
            {browserTrackView
              ? browserTrackView.durationLabel
              : formatDuration(track.duration || "PT0S")}
          </span>
        </div>
      </div>

      {(isQueueItem || canPlayNow) && (
        <div
          className={styles.actionsColumn}
          role="group"
          aria-label="Действия с треком в очереди"
        >
          {isQueueItem && (
            <button
              type="button"
              className={`${styles.actionIconButton} ${styles.dragHandle}`}
              title="Перетащить"
              aria-label="Перетащить трек в очереди"
              {...(attributes || {})}
              {...(listeners || {})}
            >
              <Move size={13} aria-hidden="true" />
            </button>
          )}

          {canPlayNow && (
            <button
              type="button"
              className={`${styles.actionIconButton} ${styles.playNowButton}`}
              onClick={handlePlayNow}
              title="Воспроизвести сейчас"
              aria-label="Воспроизвести сейчас"
              disabled={isPlayNowPending}
            >
              <Play size={13} aria-hidden="true" />
            </button>
          )}

          {isQueueItem && onDelete && (
            <button
              type="button"
              className={`${styles.actionIconButton} ${styles.removeButton}`}
              onClick={handleDelete}
              title="Удалить из очереди"
              aria-label="Удалить из очереди"
            >
              <X size={14} aria-hidden="true" />
            </button>
          )}
        </div>
      )}
    </div>
  );
}

// Экспортируем мемоизированную версию для оптимизации
export const TrackItem = memo(TrackItemComponent);
