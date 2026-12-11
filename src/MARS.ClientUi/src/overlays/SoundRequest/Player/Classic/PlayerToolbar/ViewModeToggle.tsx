import {
  ArrowDownUp,
  ChevronsDown,
  ChevronsUp,
  Clock,
  List,
} from "lucide-react";
import { memo, useMemo } from "react";
import { useShallow } from "zustand/react/shallow";

import {
  StreamerConsoleViewMode,
  usePlayerStore,
} from "../../stores/usePlayerStore";
import styles from "./ViewModeToggle.module.scss";

function ViewModeToggleComponent() {
  // Получаем viewMode напрямую из стора
  const viewMode = usePlayerStore(useShallow(state => state.viewMode));

  // Обработчик переключения режима отображения
  const handleToggle = () => {
    usePlayerStore.getState().cycleViewMode();
  };
  // Мемоизируем иконку
  const icon = useMemo(() => {
    switch (viewMode) {
      case StreamerConsoleViewMode.Default: {
        return <List size={24} />;
      }
      case StreamerConsoleViewMode.WithHistory: {
        return <Clock size={24} />;
      }
      case StreamerConsoleViewMode.Reversed: {
        return <ArrowDownUp size={24} />;
      }
      default: {
        return <List size={24} />;
      }
    }
  }, [viewMode]);

  // Мемоизируем лейбл
  const label = useMemo(() => {
    switch (viewMode) {
      case StreamerConsoleViewMode.Default: {
        return "Обычный";
      }
      case StreamerConsoleViewMode.WithHistory: {
        return "Общий";
      }
      case StreamerConsoleViewMode.Reversed: {
        return "История↓";
      }
      default: {
        return "Режим";
      }
    }
  }, [viewMode]);

  // Мемоизируем title
  const title = useMemo(() => {
    switch (viewMode) {
      case StreamerConsoleViewMode.Default: {
        return "Обычный режим: текущий трек + очередь";
      }
      case StreamerConsoleViewMode.WithHistory: {
        return "Общий режим: история → текущий трек → очередь";
      }
      case StreamerConsoleViewMode.Reversed: {
        return "Обратный режим: история + текущий трек снизу";
      }
      default: {
        return "Переключить режим отображения";
      }
    }
  }, [viewMode]);

  return (
    <button
      className={`${styles.viewModeToggle} ${styles[viewMode]}`}
      onClick={handleToggle}
      title={title}
      type="button"
      data-testid="button-view-mode-toggle"
    >
      <div className={styles.iconWrapper}>
        {icon}
        {viewMode === StreamerConsoleViewMode.Default && (
          <ChevronsDown className={styles.indicator} size={10} />
        )}
        {viewMode === StreamerConsoleViewMode.WithHistory && (
          <div className={styles.historyDots}>
            <span />
            <span />
            <span />
          </div>
        )}
        {viewMode === StreamerConsoleViewMode.Reversed && (
          <ChevronsUp className={styles.indicator} size={10} />
        )}
      </div>
      <span className={styles.label}>{label}</span>
      <div className={styles.modeIndicators}>
        <span
          className={`${styles.dot} ${viewMode === StreamerConsoleViewMode.Default ? styles.active : ""}`}
        />
        <span
          className={`${styles.dot} ${viewMode === StreamerConsoleViewMode.WithHistory ? styles.active : ""}`}
        />
        <span
          className={`${styles.dot} ${viewMode === StreamerConsoleViewMode.Reversed ? styles.active : ""}`}
        />
      </div>
    </button>
  );
}

// Экспортируем мемоизированную версию
export const ViewModeToggle = memo(ViewModeToggleComponent);
