import { CommandCarousel } from "../../components/CommandCarousel";
import styles from "./OverlayPrimitives.module.scss";

/**
 * Пустой эфир: показываем подсказки команд.
 *
 * Пока трека нет, оверлей не должен быть чёрным прямоугольником — зритель
 * видит, как заказать музыку.
 */
export function OverlayIdle() {
  return (
    <div className={styles.idle} data-testid="overlay-idle">
      <CommandCarousel />
    </div>
  );
}
