import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import CrudDetailPage from "./CrudDetailPage";
import type { DataSource, FormSchema } from "./types";

type Row = { name: string };
const schema: FormSchema<Row> = {
  fields: [{ name: "name", label: "Имя", type: "text" }],
};

describe("CrudDetailPage", () => {
  it("загружает сущность и сохраняет изменения", async () => {
    const dataSource: DataSource<Row> = {
      list: vi.fn(),
      getById: vi.fn().mockResolvedValue({ name: "Ann" }),
      create: vi.fn(),
      update: vi.fn().mockResolvedValue({ name: "Bob" }),
      remove: vi.fn(),
    } as never;
    const onSaved = vi.fn();
    renderWithProviders(
      <CrudDetailPage<Row>
        title="Карточка"
        id="1"
        dataSource={dataSource}
        formSchema={schema}
        onSaved={onSaved}
      />
    );
    const input = await screen.findByDisplayValue("Ann");
    fireEvent.change(input, { target: { value: "Bob" } });
    fireEvent.click(screen.getByText("Сохранить"));
    await waitFor(() => expect(onSaved).toHaveBeenCalledWith({ name: "Bob" }));
  });

  it("при ошибке загрузки показывает форму пустой", async () => {
    const dataSource: DataSource<Row> = {
      list: vi.fn(),
      getById: vi.fn().mockRejectedValue(new Error("not found")),
      create: vi.fn(),
      update: vi.fn(),
      remove: vi.fn(),
    } as never;
    renderWithProviders(
      <CrudDetailPage<Row>
        title="Карточка"
        id="missing"
        dataSource={dataSource}
        formSchema={schema}
      />
    );
    await waitFor(() => expect(screen.queryByText("Загрузка...")).toBeNull());
    expect(screen.getByText("Сохранить")).toBeTruthy();
  });
});
