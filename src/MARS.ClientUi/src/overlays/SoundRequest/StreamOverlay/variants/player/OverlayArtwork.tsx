import { Music } from "lucide-react";

interface OverlayArtworkProperties {
  artworkUrl?: string;
  className?: string;
}

/**
 * Обложка музыкального варианта: картинка трека или заглушка-нота.
 *
 * Размеры и обрезку задаёт класс варианта; контракт тестов — `overlay-artwork`
 * (обёртка), `overlay-artwork-image` (картинка) и `overlay-artwork-placeholder`.
 */
export function OverlayArtwork({
  artworkUrl,
  className,
}: OverlayArtworkProperties) {
  return (
    <span className={className} data-testid="overlay-artwork">
      {artworkUrl ? (
        <img src={artworkUrl} alt="" data-testid="overlay-artwork-image" />
      ) : (
        <Music aria-hidden="true" data-testid="overlay-artwork-placeholder" />
      )}
    </span>
  );
}
