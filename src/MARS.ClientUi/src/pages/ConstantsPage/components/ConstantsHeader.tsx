import { Button } from "antd";
import { RefreshCcw } from "lucide-react";

import styles from "../ConstantsPage.module.scss";

interface ConstantsHeaderProperties {
  total: number;
  overridden: number;
  lastRefreshed?: Date;
  loading: boolean;
  onRefresh: () => void;
}

const ConstantsHeader: React.FC<ConstantsHeaderProperties> = ({
  total,
  overridden,
  lastRefreshed,
  loading,
  onRefresh,
}) => (
  <header className={styles.header}>
    <div className={styles.titleBlock}>
      <h1>Константы</h1>
      <p className={styles.subtitle}>
        Каталог из <code>.constants</code> и рантайм-переопределения. Новое
        значение применяется к сервисам без перезапуска, сброс возвращает
        значение из файла.
      </p>
      <p className={styles.meta} aria-live="polite">
        <span>Всего: {total}</span>
        <span aria-hidden="true">·</span>
        <span>Переопределено: {overridden}</span>
        <span aria-hidden="true">·</span>
        <span>
          {lastRefreshed
            ? `Обновлено ${lastRefreshed.toLocaleTimeString("ru-RU")}`
            : "Ещё не обновлялось"}
        </span>
      </p>
    </div>
    <Button
      onClick={onRefresh}
      loading={loading}
      icon={<RefreshCcw size={14} aria-hidden="true" />}
    >
      Обновить
    </Button>
  </header>
);

export default ConstantsHeader;
