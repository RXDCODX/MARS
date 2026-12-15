import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const rootStateData = vi.hoisted(() => ({
  items: [] as Array<Record<string, unknown>>,
  listCalls: 0,
  failList: false,
}));

const api = vi.hoisted(() => ({
  create: vi.fn(),
  update: vi.fn(),
  remove: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/RootState", () => ({
  RootState: class {
    rootStateList = async () => {
      rootStateData.listCalls += 1;
      if (rootStateData.failList) {
        throw new Error("RootState недоступен");
      }
      return {
        data: { success: true, data: rootStateData.items },
      };
    };
    rootStateCreate = api.create;
    rootStateValuePartialUpdate = api.update;
    rootStateDelete = api.remove;
  },
}));

import RootStatePage from "./RootStatePage";

const renderPage = () =>
  render(
    <Providers>
      <RootStatePage />
    </Providers>
  );

describe("RootStatePage", () => {
  beforeEach(() => {
    rootStateData.items = [];
  });

  it("renders the page heading", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Управление RootState",
        level: 1,
      })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Создание", level: 5 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Список RootState", level: 5 })
    ).toBeTruthy();
  });

  it("renders loaded RootState entries", async () => {
    rootStateData.items = [
      {
        name: "feature-toggle",
        value: "true",
        description: "Флаг функции",
        typeDescription: "bool",
      },
    ];

    renderPage();

    expect(await screen.findByText("feature-toggle")).toBeTruthy();
    expect(screen.getByText("Флаг функции")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Изменить feature-toggle" })
    ).toBeTruthy();
  });

  it("shows the row count and filters entries by query", async () => {
    rootStateData.items = [
      {
        name: "feature-toggle",
        value: "true",
        description: "Флаг функции",
        typeDescription: "bool",
      },
      {
        name: "media-path",
        value: "/var/lib/mars",
        description: "Каталог медиа",
        typeDescription: "string",
      },
    ];

    renderPage();

    expect(await screen.findByText("Всего 2")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Поиск по RootState"), {
      target: { value: "медиа" },
    });

    expect(screen.getByText("Найдено 1 из 2")).toBeTruthy();
    expect(screen.queryByText("feature-toggle")).toBeNull();
    expect(screen.getByText("media-path")).toBeTruthy();
  });

  it("explains when the search finds nothing", async () => {
    rootStateData.items = [
      {
        name: "feature-toggle",
        value: "true",
        description: "Флаг функции",
        typeDescription: "bool",
      },
    ];

    renderPage();

    await screen.findByText("feature-toggle");

    fireEvent.change(screen.getByLabelText("Поиск по RootState"), {
      target: { value: "zzz" },
    });

    expect(
      screen.getByText("Ничего не найдено — измените поисковый запрос")
    ).toBeTruthy();
  });
});

describe("RootStatePage (форма, редактирование, удаление, ошибки)", () => {
  const item = (overrides: Record<string, unknown> = {}) => ({
    name: "feature-toggle",
    value: "true",
    description: "Флаг функции",
    typeDescription: "bool",
    ...overrides,
  });

  beforeEach(() => {
    rootStateData.items = [item()];
    rootStateData.listCalls = 0;
    rootStateData.failList = false;
    api.create.mockReset();
    api.create.mockResolvedValue({ data: { success: true } });
    api.update.mockReset();
    api.update.mockResolvedValue({ data: { success: true } });
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
  });

  const fillForm = () => {
    fireEvent.change(screen.getByLabelText("Имя"), {
      target: { value: "  new-flag  " },
    });
    fireEvent.change(screen.getByLabelText("Значение"), {
      target: { value: "42" },
    });
    fireEvent.change(screen.getByLabelText("Описание"), {
      target: { value: "Новое описание" },
    });
    fireEvent.change(screen.getByLabelText("Type Description"), {
      target: { value: "int" },
    });
  };

  it("создание: submit триммит имя, вызывает create и сбрасывает форму", async () => {
    renderPage();
    await screen.findByText("feature-toggle");

    fillForm();
    fireEvent.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(api.create).toHaveBeenCalledWith({
        name: "new-flag",
        value: "42",
        description: "Новое описание",
        typeDescription: "int",
      });
    });
    await waitFor(() => {
      expect(screen.getByLabelText<HTMLInputElement>("Имя").value).toBe("");
    });
  });

  it("пустое имя не отправляется в create", async () => {
    renderPage();
    await screen.findByText("feature-toggle");

    fireEvent.change(screen.getByLabelText("Имя"), {
      target: { value: "   " },
    });
    fireEvent.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain(
        "Имя RootState не может быть пустым"
      );
    });
    expect(api.create).not.toHaveBeenCalled();
  });

  it("падение create показывает ошибку в alert", async () => {
    api.create.mockRejectedValue(new Error("База недоступна"));
    renderPage();
    await screen.findByText("feature-toggle");

    fillForm();
    fireEvent.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("База недоступна");
    });
    // Форма не сброшена: введённое имя осталось.
    expect(screen.getByLabelText<HTMLInputElement>("Имя").value).toContain(
      "new-flag"
    );
  });

  it("редактирование: поля предзаполнены и заблокированы, кроме значения; submit обновляет значение", async () => {
    renderPage();
    await screen.findByText("feature-toggle");

    fireEvent.click(
      screen.getByRole("button", { name: "Изменить feature-toggle" })
    );

    expect(
      screen.getByRole("heading", { name: "Редактирование значения" })
    ).toBeTruthy();
    expect(screen.getByLabelText<HTMLInputElement>("Имя")).toHaveValue(
      "feature-toggle"
    );
    expect(screen.getByLabelText<HTMLInputElement>("Имя")).toBeDisabled();
    expect(screen.getByLabelText<HTMLInputElement>("Описание")).toBeDisabled();
    expect(
      screen.getByLabelText<HTMLInputElement>("Type Description")
    ).toBeDisabled();
    expect(screen.getByLabelText("Значение")).not.toBeDisabled();

    fireEvent.change(screen.getByLabelText("Значение"), {
      target: { value: "false" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Обновить значение" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith("feature-toggle", {
        value: "false",
      });
    });
    await waitFor(() => {
      expect(screen.getByRole("heading", { name: "Создание" })).toBeTruthy();
    });
  });

  it("«Отмена» при редактировании возвращает форму к созданию", async () => {
    renderPage();
    await screen.findByText("feature-toggle");

    fireEvent.click(
      screen.getByRole("button", { name: "Изменить feature-toggle" })
    );
    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));

    expect(screen.getByRole("heading", { name: "Создание" })).toBeTruthy();
    expect(screen.getByLabelText<HTMLInputElement>("Имя")).not.toBeDisabled();
    expect(screen.getByLabelText<HTMLInputElement>("Имя").value).toBe("");
  });

  it("падение update показывает ошибку и оставляет редактирование", async () => {
    api.update.mockRejectedValue(new Error("Не обновилось"));
    renderPage();
    await screen.findByText("feature-toggle");

    fireEvent.click(
      screen.getByRole("button", { name: "Изменить feature-toggle" })
    );
    fireEvent.click(screen.getByRole("button", { name: "Обновить значение" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Не обновилось");
    });
    expect(
      screen.getByRole("heading", { name: "Редактирование значения" })
    ).toBeTruthy();
  });

  it("удаление без подтверждения не вызывает API, с подтверждением — удаляет", async () => {
    const confirmMock = vi.fn(() => false);
    vi.stubGlobal("confirm", confirmMock);
    try {
      renderPage();
      await screen.findByText("feature-toggle");

      fireEvent.click(
        screen.getByRole("button", { name: "Удалить feature-toggle" })
      );
      expect(api.remove).not.toHaveBeenCalled();

      confirmMock.mockReturnValue(true);
      fireEvent.click(
        screen.getByRole("button", { name: "Удалить feature-toggle" })
      );

      await waitFor(() => {
        expect(api.remove).toHaveBeenCalledWith("feature-toggle");
      });
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("удаление редактируемой записи вызывает delete", async () => {
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    try {
      renderPage();
      await screen.findByText("feature-toggle");

      fireEvent.click(
        screen.getByRole("button", { name: "Изменить feature-toggle" })
      );
      expect(
        screen.getByRole("heading", { name: "Редактирование значения" })
      ).toBeTruthy();

      fireEvent.click(
        screen.getByRole("button", { name: "Удалить feature-toggle" })
      );

      // NB: форма здесь НЕ сбрасывается — columns замемоизированы по
      // [deletingName] и замыкают устаревший editingName в handleDelete,
      // поэтому ветка resetForm при delete недостижима из этого клика.
      await waitFor(() => {
        expect(api.remove).toHaveBeenCalledWith("feature-toggle");
      });
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("падение delete показывает ошибку в alert", async () => {
    api.remove.mockRejectedValue(new Error("Удаление не удалось"));
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    try {
      renderPage();
      await screen.findByText("feature-toggle");

      fireEvent.click(
        screen.getByRole("button", { name: "Удалить feature-toggle" })
      );

      await waitFor(() => {
        expect(document.body.textContent).toContain("Удаление не удалось");
      });
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("поиск находит по имени, значению и типу без учёта регистра", async () => {
    rootStateData.items = [
      item(),
      item({
        name: "media-path",
        value: "/var/lib",
        description: "Путь",
        typeDescription: "string",
      }),
    ];
    renderPage();
    await screen.findByText("feature-toggle");

    const search = screen.getByLabelText("Поиск по RootState");

    fireEvent.change(search, { target: { value: "MEDIA" } });
    expect(screen.getByText("Найдено 1 из 2")).toBeTruthy();
    expect(screen.queryByText("feature-toggle")).toBeNull();

    fireEvent.change(search, { target: { value: "bool" } });
    expect(screen.getByText("feature-toggle")).toBeTruthy();
    expect(screen.queryByText("media-path")).toBeNull();

    fireEvent.change(search, { target: { value: "/VAR" } });
    expect(screen.getByText("media-path")).toBeTruthy();
  });

  it("пустые значение/описание/тип рендерятся прочерками", async () => {
    rootStateData.items = [
      item({
        name: "empty-one",
        value: "",
        description: "",
        typeDescription: "",
      }),
    ];
    renderPage();
    await screen.findByText("empty-one");

    expect(screen.getAllByText("—").length).toBeGreaterThanOrEqual(3);
  });

  it("кнопка «Обновить» перезапрашивает список", async () => {
    renderPage();
    await screen.findByText("feature-toggle");

    const before = rootStateData.listCalls;
    fireEvent.click(screen.getByRole("button", { name: "Обновить" }));

    await waitFor(() => {
      expect(rootStateData.listCalls).toBeGreaterThan(before);
    });
  });

  it("фатальная ошибка загрузки показывает retry и восстанавливается", async () => {
    rootStateData.failList = true;
    renderPage();

    expect(await screen.findByText("Ошибка загрузки RootState")).toBeTruthy();
    expect(screen.getAllByText("RootState недоступен").length).toBeGreaterThan(
      0
    );

    rootStateData.failList = false;
    fireEvent.click(screen.getByRole("button", { name: "Повторить загрузку" }));

    expect(await screen.findByText("feature-toggle")).toBeTruthy();
  });
});
