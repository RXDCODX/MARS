import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import DataTable from "./DataTable";

interface Row {
  key: string;
  name: string;
  value: number;
}

const columns = [
  { title: "Имя", dataIndex: "name", key: "name" as const },
  { title: "Значение", dataIndex: "value", key: "value" as const },
];

describe("DataTable", () => {
  it("renders column headers and row cells", () => {
    const rows: Row[] = [{ key: "row-1", name: "Альфа", value: 42 }];
    const { container } = render(
      <DataTable<Row>
        columns={columns}
        dataSource={rows}
        pagination={false}
        rowKey="key"
      />
    );

    expect(container.querySelectorAll(":scope thead th")).toHaveLength(2);
    expect(screen.getByText("Имя")).toBeTruthy();
    expect(screen.getByText("Альфа")).toBeTruthy();
    expect(screen.getByText("42")).toBeTruthy();
  });

  it("uses the explicit empty text when there are no rows", () => {
    render(
      <DataTable<Row>
        columns={columns}
        dataSource={[]}
        pagination={false}
        rowKey="key"
        emptyText="Пусто"
      />
    );

    expect(screen.getByText("Пусто")).toBeTruthy();
  });

  it("falls back to the default empty text", () => {
    render(
      <DataTable<Row>
        columns={columns}
        dataSource={[]}
        pagination={false}
        rowKey="key"
      />
    );

    expect(screen.getByText("Нет данных")).toBeTruthy();
  });

  it("shows a spinner while loading", () => {
    const { container } = render(
      <DataTable<Row>
        columns={columns}
        dataSource={[{ key: "row-1", name: "Альфа", value: 1 }]}
        pagination={false}
        rowKey="key"
        loading
      />
    );

    expect(container.querySelector('[class*="ant-spin"]')).toBeTruthy();
  });
});
