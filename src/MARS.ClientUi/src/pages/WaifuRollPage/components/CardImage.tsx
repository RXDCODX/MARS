import { ImageOff } from "lucide-react";
import { memo, type ReactNode, useState } from "react";

import styles from "../WaifuRollPage.module.scss";

interface CardImageProps {
  src?: string | null;
  alt: string;
  /** Иконка-заглушка, если картинки нет или она не загрузилась. */
  fallback?: ReactNode;
  testId?: string;
}

/**
 * Картинка карточки с осмысленной заглушкой.
 *
 * Раньше ошибка загрузки просто скрывала `<img>`, и карточка оставалась пустой
 * серой плашкой. Здесь ошибка и отсутствие адреса дают одинаковую заглушку, так
 * что пустое место не выдаёт себя за загруженную картинку.
 */
const CardImage: React.FC<CardImageProps> = ({
  src,
  alt,
  fallback,
  testId,
}) => {
  const [failedSrc, setFailedSrc] = useState<string>();
  const hasError = src !== undefined && failedSrc === src;

  if (!src || hasError) {
    return (
      <div
        className={styles.cardImage}
        data-testid={testId ? `${testId}-placeholder` : undefined}
      >
        <div className={styles.avatarPlaceholder}>
          {fallback ?? <ImageOff size={32} aria-hidden="true" />}
        </div>
      </div>
    );
  }

  return (
    <div className={styles.cardImage} data-testid={testId}>
      <img
        src={src}
        alt={alt}
        loading="lazy"
        onError={() => setFailedSrc(src)}
      />
    </div>
  );
};

export default memo(CardImage);
