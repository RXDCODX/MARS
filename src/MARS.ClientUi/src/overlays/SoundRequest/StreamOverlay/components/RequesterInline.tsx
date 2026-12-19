import type { CSSProperties } from "react";
import { useState } from "react";

interface RequesterInlineProperties {
  requester: string;
  avatarUrl?: string;
  color?: string;
  prefix?: string;
  avatarSize?: string;
}

export function RequesterInline({
  requester,
  avatarUrl,
  color,
  prefix = "",
  avatarSize = "1.25em",
}: RequesterInlineProperties) {
  const [avatarFailed, setAvatarFailed] = useState(false);
  const visibleAvatar = avatarFailed ? undefined : avatarUrl;
  const avatarStyle: CSSProperties = {
    width: avatarSize,
    height: avatarSize,
    borderRadius: "50%",
    objectFit: "cover",
    verticalAlign: "middle",
    marginRight: "0.35em",
  };

  return (
    <>
      {visibleAvatar && (
        <img
          src={visibleAvatar}
          alt=""
          style={avatarStyle}
          onError={() => setAvatarFailed(true)}
        />
      )}
      <span style={color ? { color } : undefined}>
        {prefix}
        {requester}
      </span>
    </>
  );
}
