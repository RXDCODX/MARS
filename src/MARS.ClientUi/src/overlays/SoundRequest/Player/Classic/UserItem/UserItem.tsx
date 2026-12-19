import { memo, useMemo, useState } from "react";

import { useTwitchUserProfile } from "../../hooks";
import { getRequestedByString } from "../../utils";
import styles from "../SoundRequestPlayerClassic.module.scss";

interface UserItemProperties {
  requestedByTwitchId?: string;
  requestedByDisplayName?: string;
  lastTimePlays?: string;
  trackId?: string;
  isCurrent?: boolean;
  waitLabel?: string | null;
  onMouseEnter?: () => void;
  onMouseLeave?: () => void;
}

function UserItemComponent({
  requestedByTwitchId,
  requestedByDisplayName,
  lastTimePlays: requestedAt,
  trackId,
  isCurrent = false,
  waitLabel,
  onMouseEnter,
  onMouseLeave,
}: UserItemProperties) {
  const displayName = getRequestedByString(
    requestedByDisplayName,
    requestedByTwitchId
  );

  const profile = useTwitchUserProfile(requestedByTwitchId);
  const [avatarFailed, setAvatarFailed] = useState(false);
  const avatarUrl = avatarFailed ? undefined : profile?.profileImageUrl;

  const formattedDate = useMemo(
    () => (requestedAt ? new Date(requestedAt).toLocaleString() : ""),
    [requestedAt]
  );

  return (
    <div
      className={`${styles.userRow} ${isCurrent ? `${styles.sticky} ${styles.current}` : ""}`}
      data-track-id={trackId}
      data-testid={`user-item-${requestedByTwitchId ?? "unknown"}`}
      onMouseEnter={onMouseEnter}
      onMouseLeave={onMouseLeave}
      key={`${requestedByTwitchId ?? "unknown"}+${trackId ?? "track"}`}
    >
      <div className={styles.avatar}>
        {avatarUrl ? (
          <img src={avatarUrl} alt="" onError={() => setAvatarFailed(true)} />
        ) : (
          <div className={styles.avatarPlaceholder} />
        )}
      </div>
      <div className={styles.userBody}>
        <div
          className={styles.userName}
          style={profile?.chatColor ? { color: profile.chatColor } : undefined}
        >
          {displayName}
        </div>
        <div className={styles.userMeta}>{formattedDate}</div>
      </div>
      {waitLabel && <span className={styles.userWait}>{waitLabel}</span>}
    </div>
  );
}

// Экспортируем мемоизированную версию для оптимизации
export const UserItem = memo(UserItemComponent);
