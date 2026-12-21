import { Music, Play } from "lucide-react";
import { memo } from "react";

import type { QueueItem } from "@/shared/api";

import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./SoundRequestPlayerTabbed.module.scss";

interface TabbedHistoryCardProperties {
  item: QueueItem;
  isPlayNowPending?: boolean;
  onPlayNow: (queueItemId: string) => void;
}

function TabbedHistoryCardComponent({
  item,
  isPlayNowPending = false,
  onPlayNow,
}: TabbedHistoryCardProperties) {
  const track = item.track;

  return (
    <li
      className={styles.historyCard}
      data-testid={`tabbed-history-${item.id}`}
    >
      <span className={styles.historyCover}>
        {track?.artworkUrl ? (
          <img src={track.artworkUrl} alt="" />
        ) : (
          <Music size={20} aria-hidden="true" />
        )}
        <button
          type="button"
          className={styles.historyPlay}
          onClick={() => onPlayNow(item.id)}
          disabled={isPlayNowPending}
          aria-label={`Запустить «${track?.trackName}» сейчас`}
        >
          <Play size={16} aria-hidden="true" />
        </button>
      </span>
      <span className={styles.historyName}>{track?.trackName}</span>
      <span className={styles.historyMeta}>
        <span className={styles.historyMetaText}>
          {getAuthorsString(track?.authors)} ·{" "}
          {formatDuration(track?.duration ?? "PT0S")}
        </span>
        <TrackPlatformBadge track={track} className={styles.platformBadge} />
      </span>
      <span className={styles.historyRequester}>
        <RequesterInline
          displayName={item.requestedByDisplayName}
          twitchId={item.requestedByTwitchId}
        />
      </span>
    </li>
  );
}

export const TabbedHistoryCard = memo(TabbedHistoryCardComponent);
