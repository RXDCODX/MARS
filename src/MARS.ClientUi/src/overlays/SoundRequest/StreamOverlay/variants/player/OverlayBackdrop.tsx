import styles from "./OverlayPrimitives.module.scss";

interface OverlayBackdropProperties {
  artworkUrl?: string;
  /** Насколько сильно размывать обложку. */
  blur?: number;
}

/**
 * Размытая обложка как фон кадра.
 *
 * Нужна, когда видео не занимает весь кадр: без подложки по краям остаётся
 * чёрный прямоугольник, который в OBS выглядит как обрезка.
 */
export function OverlayBackdrop({
  artworkUrl,
  blur = 48,
}: OverlayBackdropProperties) {
  if (!artworkUrl) {
    return null;
  }

  return (
    <div
      className={styles.backdrop}
      data-testid="overlay-backdrop"
      aria-hidden="true"
    >
      <img
        src={artworkUrl}
        alt=""
        className={styles.backdropImage}
        style={{ filter: `blur(${blur}px) saturate(1.4) brightness(0.8)` }}
      />
      <div className={styles.backdropScrim} />
    </div>
  );
}
