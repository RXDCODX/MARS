import { Database, History, KeyRound } from "lucide-react";

import styles from "../EnvironmentVariablesPage.module.scss";
import {
  selectLastUpdated,
  selectTotalVariables,
  useEnvironmentVariablesStore,
} from "../store/useEnvironmentVariablesStore";
import { formatDateTime } from "../utils/formatDateTime";

const EnvironmentVariablesHeader: React.FC = () => {
  const totalVariables = useEnvironmentVariablesStore(selectTotalVariables);
  const lastUpdatedRaw = useEnvironmentVariablesStore(selectLastUpdated);

  return (
    <div className={styles.header}>
      <div>
        <h1>
          <Database size={20} aria-hidden="true" />
          Управление переменными окружения
        </h1>
        <p>Просмотр и редактирование переменных окружения MARS.</p>
      </div>
      <div className={styles.headerMeta}>
        <span className={styles.metaItem}>
          <KeyRound size={14} aria-hidden="true" />
          {totalVariables} переменных
        </span>
        <span className={styles.metaItem}>
          <History size={14} aria-hidden="true" />
          Обновлено: {formatDateTime(lastUpdatedRaw)}
        </span>
      </div>
    </div>
  );
};

export default EnvironmentVariablesHeader;
