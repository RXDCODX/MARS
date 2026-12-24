import { Input, Segmented } from "antd";
import { Search } from "lucide-react";

import styles from "../ConstantsPage.module.scss";
import type { ConstantFilter } from "../ConstantsPage.types";

interface ConstantsToolbarProperties {
  search: string;
  onSearchChange: (value: string) => void;
  filter: ConstantFilter;
  onFilterChange: (value: ConstantFilter) => void;
  counts: Record<ConstantFilter, number>;
  disabled: boolean;
}

const FILTER_LABELS: Record<ConstantFilter, string> = {
  all: "Все",
  overridden: "Переопределённые",
  default: "По умолчанию",
  orphan: "Сироты",
};

const ConstantsToolbar: React.FC<ConstantsToolbarProperties> = ({
  search,
  onSearchChange,
  filter,
  onFilterChange,
  counts,
  disabled,
}) => {
  const options = (Object.keys(FILTER_LABELS) as ConstantFilter[]).map(
    value => ({
      value,
      label: `${FILTER_LABELS[value]} (${counts[value]})`,
    })
  );

  return (
    <div className={styles.toolbar}>
      <Input
        allowClear
        prefix={<Search size={14} aria-hidden="true" />}
        placeholder="Поиск по ключу, описанию, C# и значению"
        aria-label="Поиск по константам"
        className={styles.searchInput}
        value={search}
        onChange={event => onSearchChange(event.target.value)}
        disabled={disabled}
      />
      <div
        className={styles.filterScroll}
        role="group"
        aria-label="Фильтр констант"
      >
        <Segmented
          options={options}
          value={filter}
          onChange={value => onFilterChange(value as ConstantFilter)}
          disabled={disabled}
        />
      </div>
    </div>
  );
};

export default ConstantsToolbar;
