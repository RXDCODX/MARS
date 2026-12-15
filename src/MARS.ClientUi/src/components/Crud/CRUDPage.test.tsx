import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import CRUDPage from "./CRUDPage";
import type { DataSource } from "./types";

interface Row {
  id: number;
  name: string;
  count: number;
}

const rows: Row[] = [
  { id: 1, name: "Альфа", count: 10 },
  { id: 2, name: "Бета", count: 20 },
];

function makeDataSource() {
  return {
    list: vi.fn(async () => ({ items: rows, total: rows.length })),
    getById: vi.fn(
      async (id: string | number) => rows.find(r => r.id === id) ?? rows[0]
    ),
    create: vi.fn(async (payload: Partial<Row>) => ({
      id: 3,
      name: payload.name ?? "",
      count: payload.count ?? 0,
    })),
    update: vi.fn(async (id: string | number, payload: Partial<Row>) => ({
      id: Number(id),
      name: payload.name ?? "",
      count: payload.count ?? 0,
    })),
    remove: vi.fn(async () => {}),
  } satisfies DataSource<Row>;
}

function setup(
  overrides: Partial<DataSource<Row>> & Record<string, unknown> = {}
) {
  const dataSource = { ...makeDataSource(), ...overrides };
  const onCreated = vi.fn();
  const onUpdated = vi.fn();
  const onDeleted = vi.fn();
  render(
    <Providers>
      <CRUDPage<Row>
        title="Элементы"
        dataSource={dataSource as DataSource<Row>}
        columns={[
          { id: "name", header: "Название", accessor: "name", sortable: true },
          { id: "count", header: "Число", accessor: row => row.count },
        ]}
        formSchema={{
          fields: [
            { name: "name", label: "Название", type: "text", required: true },
            { name: "count", label: "Число", type: "number" },
          ],
        }}
        onCreated={onCreated}
        onUpdated={onUpdated}
        onDeleted={onDeleted}
      />
    </Providers>
  );
  return { dataSource, onCreated, onUpdated, onDeleted };
}

describe("CRUDPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("загружает и рендерит строки, заголовок и пагинацию", async () => {
    const { dataSource } = setup();

    expect(await screen.findByText("Альфа")).toBeTruthy();
    expect(screen.getByText("Бета")).toBeTruthy();
    expect(screen.getByText("Элементы")).toBeTruthy();
    expect(screen.getByText("Стр. 1 / 1")).toBeTruthy();
    expect(dataSource.list).toHaveBeenCalledWith(
      expect.objectContaining({ page: 1, pageSize: 10, search: "" })
    );
  });

  it("пустой список показывает «Нет данных»", async () => {
    setup({ list: vi.fn(async () => ({ items: [], total: 0 })) });

    expect(await screen.findByText("Нет данных")).toBeTruthy();
  });

  it("поиск перезапрашивает список с параметром search", async () => {
    const { dataSource } = setup();
    await screen.findByText("Альфа");

    fireEvent.change(screen.getByPlaceholderText("Поиск..."), {
      target: { value: "аль" },
    });

    await waitFor(() => {
      expect(dataSource.list).toHaveBeenCalledWith(
        expect.objectContaining({ search: "аль", page: 1 })
      );
    });
  });

  it("сортировка по клику на заголовок меняет sortBy/sortDir", async () => {
    const { dataSource } = setup();
    await screen.findByText("Альфа");

    fireEvent.click(screen.getByRole("button", { name: /Название/ }));

    await waitFor(() => {
      expect(dataSource.list).toHaveBeenCalledWith(
        expect.objectContaining({ sortBy: "name", sortDir: "asc" })
      );
    });

    fireEvent.click(screen.getByRole("button", { name: /Название/ }));

    await waitFor(() => {
      expect(dataSource.list).toHaveBeenCalledWith(
        expect.objectContaining({ sortBy: "name", sortDir: "desc" })
      );
    });
  });

  it("создаёт запись через модалку и вызывает onCreated", async () => {
    const { dataSource, onCreated } = setup();
    await screen.findByText("Альфа");

    fireEvent.click(screen.getByRole("button", { name: "Создать" }));

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Создать запись")).toBeTruthy();

    fireEvent.change(within(dialog).getByLabelText(/Название/), {
      target: { value: "Гамма" },
    });
    fireEvent.change(within(dialog).getByLabelText("Число"), {
      target: { value: "5" },
    });
    fireEvent.click(within(dialog).getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(dataSource.create).toHaveBeenCalledWith({
        name: "Гамма",
        count: 5,
      });
    });
    await waitFor(() => {
      expect(onCreated).toHaveBeenCalledWith({
        id: 3,
        name: "Гамма",
        count: 5,
      });
    });
  });

  it("редактирует запись через модалку и вызывает onUpdated", async () => {
    const { dataSource, onUpdated } = setup();
    await screen.findByText("Альфа");

    fireEvent.click(screen.getAllByRole("button", { name: "Изменить" })[1]);

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Изменить запись")).toBeTruthy();
    expect(within(dialog).getByLabelText(/Название/)).toHaveValue("Бета");

    fireEvent.change(within(dialog).getByLabelText(/Название/), {
      target: { value: "Бета-2" },
    });
    fireEvent.click(within(dialog).getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(dataSource.update).toHaveBeenCalledWith(
        2,
        expect.objectContaining({ name: "Бета-2" })
      );
    });
    await waitFor(() => {
      expect(onUpdated).toHaveBeenCalled();
    });
  });

  it("удаляет запись через модалку подтверждения и вызывает onDeleted", async () => {
    const { dataSource, onDeleted } = setup();
    await screen.findByText("Альфа");

    fireEvent.click(screen.getAllByRole("button", { name: "Удалить" })[0]);

    const dialog = await screen.findByRole("dialog");
    expect(dialog.textContent).toContain("Действительно удалить запись?");

    fireEvent.click(within(dialog).getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(dataSource.remove).toHaveBeenCalledWith(1);
    });
    await waitFor(() => {
      expect(onDeleted).toHaveBeenCalledWith(1);
    });
  });

  it("ошибка загрузки не ломает страницу", async () => {
    setup({
      list: vi.fn(async () => {
        throw new Error("сервис недоступен");
      }),
    });

    expect(await screen.findByText("Нет данных")).toBeTruthy();
    expect(screen.getByText("Элементы")).toBeTruthy();
  });

  it("пагинация листает страницы, когда всего больше одной страницы", async () => {
    const list = vi.fn(async () => ({ items: rows, total: 25 }));
    setup({ list });
    await screen.findByText("Альфа");

    expect(screen.getByText("Стр. 1 / 3")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "»" }));

    await waitFor(() => {
      expect(screen.getByText("Стр. 3 / 3")).toBeTruthy();
      expect(list).toHaveBeenCalledWith(expect.objectContaining({ page: 3 }));
    });
  });

  it("кнопки « вперёд/назад листают между страницами", async () => {
    const list = vi.fn(async () => ({ items: rows, total: 25 }));
    setup({ list });
    await screen.findByText("Альфа");

    fireEvent.click(screen.getByRole("button", { name: "»" }));
    await waitFor(() => expect(screen.getByText("Стр. 3 / 3")).toBeTruthy());

    fireEvent.click(screen.getByRole("button", { name: "«" }));
    await waitFor(() => {
      expect(screen.getByText("Стр. 1 / 3")).toBeTruthy();
      expect(list).toHaveBeenCalledWith(expect.objectContaining({ page: 1 }));
    });

    fireEvent.click(screen.getByRole("button", { name: "›" }));
    await waitFor(() => {
      expect(screen.getByText("Стр. 2 / 3")).toBeTruthy();
      expect(list).toHaveBeenCalledWith(expect.objectContaining({ page: 2 }));
    });

    fireEvent.click(screen.getByRole("button", { name: "‹" }));
    await waitFor(() => {
      expect(screen.getByText("Стр. 1 / 3")).toBeTruthy();
      expect(list).toHaveBeenCalledWith(expect.objectContaining({ page: 1 }));
    });
  });

  it("смена размера страницы перезапрашивает с новым pageSize и page=1", async () => {
    const list = vi.fn(async () => ({ items: rows, total: 25 }));
    setup({ list });
    await screen.findByText("Альфа");

    const select = document.querySelector("select") as HTMLSelectElement;
    fireEvent.change(select, { target: { value: "20" } });

    await waitFor(() => {
      expect(list).toHaveBeenCalledWith(
        expect.objectContaining({ page: 1, pageSize: 20 })
      );
    });
  });

  it("filtersRenderer: setter сбрасывает страницу и применяет фильтры", async () => {
    const list = vi.fn(async () => ({ items: rows, total: 25 }));
    const dataSource = { ...makeDataSource(), list };
    render(
      <Providers>
        <CRUDPage<Row>
          title="Элементы"
          dataSource={dataSource as DataSource<Row>}
          columns={[{ id: "name", header: "Название", accessor: "name" }]}
          formSchema={{
            fields: [{ name: "name", label: "Название", type: "text" }],
          }}
          filtersRenderer={(_filters, setFilters) => (
            <button
              type="button"
              onClick={() => setFilters({ name: "zz" } as never)}
            >
              Применить фильтр
            </button>
          )}
        />
      </Providers>
    );
    await screen.findByText("Альфа");

    fireEvent.click(screen.getByText("Применить фильтр"));

    await waitFor(() => {
      expect(list).toHaveBeenCalledWith(
        expect.objectContaining({
          page: 1,
          filters: expect.objectContaining({ name: "zz" }),
        })
      );
    });
  });
});
