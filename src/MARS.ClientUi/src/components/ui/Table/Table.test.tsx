/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import Table from "./index";

interface Row {
  key: string;
  name: string;
}

const columns = [{ title: "Имя", dataIndex: "name", key: "name" }];

const rows: Row[] = Array.from({ length: 15 }, (_unused, index) => ({
  key: `row-${index}`,
  name: `Строка ${index}`,
}));

describe("Table", () => {
  it("renders headers and every row without pagination by default", () => {
    const { container } = renderWithProviders(
      <Table<Row> columns={columns} dataSource={rows} rowKey="key" />
    );

    expect(screen.getByText("Имя")).toBeTruthy();
    expect(screen.getByText("Строка 0")).toBeTruthy();
    expect(screen.getByText("Строка 14")).toBeTruthy();
    expect(container.querySelector(".ant-pagination")).toBeNull();
  });

  it("keeps a pagination passed explicitly by the caller", () => {
    const { container } = renderWithProviders(
      <Table<Row>
        columns={columns}
        dataSource={rows}
        rowKey="key"
        pagination={{ pageSize: 5 }}
      />
    );

    expect(container.querySelector(".ant-pagination")).toBeTruthy();
  });

  it("draws the grid border when bordered is requested", () => {
    const { container } = renderWithProviders(
      <Table<Row> columns={columns} dataSource={rows} rowKey="key" bordered />
    );

    expect(container.querySelector(".ant-table-bordered")).toBeTruthy();
  });

  it("forwards the caller class name", () => {
    const { container } = renderWithProviders(
      <Table<Row>
        columns={columns}
        dataSource={rows}
        rowKey="key"
        className="users-table"
      />
    );

    expect(container.querySelector(".users-table")).toBeTruthy();
  });
});
