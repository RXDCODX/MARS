import { Gamepad2 } from "lucide-react";
import { useState } from "react";

interface TekkenAvatarProps {
  avatarUrl: string | null;
  name: string;
  platformLabel?: string | null;
  className?: string;
}

/**
 * Аватар игрока Tekken с запасным вариантом для консолей и битых ссылок.
 */
export const TekkenAvatar = ({
  avatarUrl,
  name,
  platformLabel,
  className,
}: TekkenAvatarProps) => {
  const [failedUrl, setFailedUrl] = useState<string | null>(null);

  if (avatarUrl && failedUrl !== avatarUrl) {
    return (
      <img
        className={className}
        src={avatarUrl}
        alt={`Аватар ${name}`}
        onError={() => setFailedUrl(avatarUrl)}
      />
    );
  }

  const label = platformLabel
    ? `Аватар ${name}, ${platformLabel}`
    : `Аватар ${name}`;

  return (
    <span className={className} role="img" aria-label={label}>
      <Gamepad2 aria-hidden="true" />
    </span>
  );
};

export default TekkenAvatar;
