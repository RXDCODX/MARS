import type { TableProps as AntTableProps } from "antd";
import { Table as AntTable } from "antd";
import type { ReactNode } from "react";

export interface DataTableProps<T extends object> extends AntTableProps<T> {
  emptyText?: ReactNode;
}

const DataTable = <T extends object>({
  emptyText,
  locale,
  ...rest
}: DataTableProps<T>) => (
  <AntTable<T>
    locale={{
      ...locale,
      emptyText: emptyText ?? locale?.emptyText ?? "Нет данных",
    }}
    {...rest}
  />
);

export default DataTable;
