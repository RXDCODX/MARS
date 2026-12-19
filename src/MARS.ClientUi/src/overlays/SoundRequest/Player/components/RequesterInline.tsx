import type { CSSProperties } from "react";
import { useState } from "react";

import { useTwitchUserProfile } from "../hooks";
import { getRequestedByString } from "../utils";

interface RequesterInlineProperties {
  displayName?: string;
  twitchId?: string;
  waitLabel?: string | null;
  className?: string;
  avatarSize?: string;
}

export function RequesterInline({
  displayName,
  twitchId,
  waitLabel,
  className,
  avatarSize = "1.5em",
}: RequesterInlineProperties) {
  const profile = useTwitchUserProfile(twitchId);
  const [avatarFailed, setAvatarFailed] = useState(false);
  const name = getRequestedByString(displayName, twitchId);
  const avatarUrl = avatarFailed ? undefined : profile?.profileImageUrl;

  const avatarStyle: CSSProperties = {
    width: avatarSize,
    height: avatarSize,
    borderRadius: "50%",
    objectFit: "cover",
    verticalAlign: "middle",
    marginRight: "0.35em",
    flexShrink: 0,
  };

  return (
    <span
      className={className}
      style={profile?.chatColor ? { color: profile.chatColor } : undefined}
    >
      {avatarUrl && (
        <img
          src={avatarUrl}
          alt=""
          style={avatarStyle}
          onError={() => setAvatarFailed(true)}
        />
      )}
      <span>{name}</span>
      {waitLabel && (
        <span
          style={{
            marginLeft: "0.45em",
            fontSize: "0.82em",
            opacity: 0.75,
            whiteSpace: "nowrap",
          }}
        >
          {waitLabel}
        </span>
      )}
    </span>
  );
}
