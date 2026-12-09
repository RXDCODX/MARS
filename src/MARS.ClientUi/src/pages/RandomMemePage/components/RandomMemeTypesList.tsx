import { Alert, Button, Flex, Spin } from "antd";
import { Edit, Eye, Folder, Plus, RefreshCw, Trash2 } from "lucide-react";
import { memo } from "react";

import { RandomMemeTypesListProps as RandomMemeTypesListProperties } from "../RandomMemePage.types";
import styles from "../RandomMemePage.module.scss";

const RandomMemeTypesList: React.FC<RandomMemeTypesListProperties> = ({
  memeTypes,
  isLoading,
  error,
  onRefresh,
  onViewDetails,
  onEdit,
  onDelete,
  onCreate,
}) => {
  if (isLoading && memeTypes.length === 0) {
    return (
      <div className={styles.loadingBox}>
        <Spin size="large" />
        <p className={styles.loadingText}>Загрузка типов мемов...</p>
      </div>
    );
  }

  return (
    <div>
      <div className={styles.pageHeader}>
        <h1 className={styles.pageTitle}>
          Типы мемов
          <span className={styles.titleCount}>{memeTypes.length}</span>
        </h1>
        <Flex gap={8} wrap="wrap">
          <Button
            size="small"
            onClick={onRefresh}
            disabled={isLoading}
            icon={<RefreshCw size={14} />}
          >
            Обновить
          </Button>
          <Button
            type="primary"
            size="small"
            onClick={onCreate}
            icon={<Plus size={14} />}
          >
            Добавить тип
          </Button>
        </Flex>
      </div>

      {error && (
        <Alert
          type="error"
          showIcon
          message="Ошибка загрузки"
          description={error}
          className={styles.alert}
        />
      )}

      {memeTypes.length === 0 ? (
        <div className={styles.emptyState}>
          <Folder size={32} className={styles.emptyIcon} aria-hidden="true" />
          <p className={styles.emptyTitle}>Типы мемов не найдены</p>
          <p className={styles.emptyText}>Создайте первый тип мема</p>
        </div>
      ) : (
        <div className={styles.grid}>
          {memeTypes.map(type => (
            <article
              key={type.id}
              className={styles.itemCard}
              onClick={() => onViewDetails(type)}
            >
              <div className={styles.itemHead}>
                <span className={styles.itemTitle} title={type.name}>
                  {type.name}
                </span>
                <span className={styles.itemMeta}>
                  #{type.id} · {type.folderPath}
                </span>
              </div>
              <Flex gap={4} className={styles.itemActions}>
                <Button
                  size="small"
                  onClick={e => {
                    e.stopPropagation();
                    onViewDetails(type);
                  }}
                  icon={<Eye size={14} />}
                  aria-label="Просмотр"
                  title="Просмотр"
                />
                <Button
                  size="small"
                  onClick={e => {
                    e.stopPropagation();
                    onEdit(type);
                  }}
                  icon={<Edit size={14} />}
                  aria-label="Редактировать"
                  title="Редактировать"
                />
                <Button
                  danger
                  size="small"
                  onClick={e => {
                    e.stopPropagation();
                    onDelete(type);
                  }}
                  icon={<Trash2 size={14} />}
                  aria-label="Удалить"
                  title="Удалить"
                />
              </Flex>
            </article>
          ))}
        </div>
      )}
    </div>
  );
};

export default memo(RandomMemeTypesList);
