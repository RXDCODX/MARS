import { Badge, Card } from "antd";
import { KeyRound } from "lucide-react";

import { DataTable, StateBlock } from "@/components/ui";
import { useSiteColors } from "@/shared/utils/useSiteColors";

import styles from "../EnvironmentVariablesPage.module.scss";
import {
  selectFilteredVariables,
  useEnvironmentVariablesStore,
} from "../store/useEnvironmentVariablesStore";
import { formatDateTime } from "../utils/formatDateTime";

const EnvironmentVariablesTable: React.FC = () => {
  const colors = useSiteColors();
  const filteredVariables = useEnvironmentVariablesStore(
    selectFilteredVariables
  );
  const isLoading = useEnvironmentVariablesStore(state => state.isLoading);
  const searchQuery = useEnvironmentVariablesStore(state => state.searchQuery);
  const selectedKey = useEnvironmentVariablesStore(state => state.selectedKey);
  const selectVariable = useEnvironmentVariablesStore(
    state => state.selectVariable
  );

  const columns = [
    {
      title: "Ключ",
      dataIndex: "key",
      key: "key",
      render: (key: string) => (
        <div style={{ display: "flex", alignItems: "center", gap: "0.5rem" }}>
          <KeyRound size={16} />
          <span>{key}</span>
        </div>
      ),
    },
    {
      title: "Описание",
      dataIndex: "description",
      key: "description",
      render: (description: string) => description || "—",
    },
    {
      title: "Значение",
      dataIndex: "value",
      key: "value",
      render: (value: string) => (
        <span className={styles.valuePreview}>{value || "—"}</span>
      ),
    },
    {
      title: "Обновлено",
      dataIndex: "updatedAt",
      key: "updatedAt",
      render: (updatedAt: string) => (
        <span className={styles.timestamp}>{formatDateTime(updatedAt)}</span>
      ),
    },
    {
      title: "Создано",
      dataIndex: "createdAt",
      key: "createdAt",
      render: (createdAt: string) => (
        <span className={styles.timestamp}>{formatDateTime(createdAt)}</span>
      ),
    },
  ];

  if (isLoading) {
    return (
      <Card
        className={styles.tableCard}
        style={{
          backgroundColor: colors.background.card,
          borderColor: colors.border.primary,
        }}
      >
        <StateBlock.Loading message="Загрузка переменных..." />
      </Card>
    );
  }

  if (filteredVariables.length === 0) {
    return (
      <Card
        className={styles.tableCard}
        style={{
          backgroundColor: colors.background.card,
          borderColor: colors.border.primary,
        }}
      >
        <StateBlock.Empty
          description={
            searchQuery
              ? `По запросу "${searchQuery}" ничего не найдено. Попробуйте изменить критерии поиска.`
              : "Создайте первую переменную окружения, чтобы она появилась в списке."
          }
        />
      </Card>
    );
  }

  return (
    <Card
      className={styles.tableCard}
      style={{
        backgroundColor: colors.background.card,
        borderColor: colors.border.primary,
      }}
    >
      <div
        className={styles.tableHeader}
        style={{
          backgroundColor: colors.background.secondary,
          borderColor: colors.border.primary,
        }}
      >
        <h2>Список переменных</h2>
        <Badge
          count={filteredVariables.length}
          style={{ backgroundColor: "#1677ff" }}
        />
      </div>
      <div className={styles.tableWrapper}>
        <DataTable
          dataSource={filteredVariables}
          columns={columns}
          rowKey="key"
          pagination={false}
          onRow={record => ({
            tabIndex: 0,
            "aria-selected": selectedKey === record.key,
            onClick: () => selectVariable(record.key),
            onKeyDown: event => {
              if (event.key !== "Enter" && event.key !== " ") {
                return;
              }

              event.preventDefault();
              selectVariable(record.key);
            },
            style: {
              cursor: "pointer",
              backgroundColor:
                selectedKey === record.key
                  ? "var(--chakra-colors-blue-50, #e6f4ff)"
                  : undefined,
            },
          })}
          className={styles.table}
        />
      </div>
    </Card>
  );
};

export default EnvironmentVariablesTable;
