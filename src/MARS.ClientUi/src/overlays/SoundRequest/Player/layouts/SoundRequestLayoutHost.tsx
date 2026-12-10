import { Suspense } from "react";

import { LAYOUT_REGISTRY } from "./layouts";
import { LayoutSwitcher } from "./LayoutSwitcher";
import styles from "./SoundRequestLayoutHost.module.scss";
import { useSelectedLayout } from "./useSelectedLayout";

/**
 * Хост раскладок пульта.
 *
 * Рендерит выбранную раскладку и общий переключатель темы. Инициализация
 * SignalR и регистрация actions остаются выше — в `SoundRequestPlayer`, поэтому
 * переключение темы не пересоздаёт соединение и не сбрасывает очередь.
 */
export function SoundRequestLayoutHost() {
  const { layout, setLayout } = useSelectedLayout();
  const ActiveLayout = LAYOUT_REGISTRY[layout].component;

  return (
    <div
      className={styles.root}
      data-testid="sr-layout-host"
      data-layout={layout}
    >
      <Suspense
        fallback={
          <div className={styles.fallback} role="status">
            Загрузка раскладки…
          </div>
        }
      >
        <ActiveLayout />
      </Suspense>

      <LayoutSwitcher currentLayout={layout} onSelect={setLayout} />
    </div>
  );
}
