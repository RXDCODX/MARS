import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const apiState = vi.hoisted(() => ({
  catalog: [] as Array<Record<string, unknown>>,
  overrides: [] as Array<Record<string, unknown>>,
  catalogCalls: 0,
  failCatalog: false,
}));

const api = vi.hoisted(() => ({
  create: vi.fn(),
  updateValue: vi.fn(),
  remove: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/ConstantOverride", () => ({
  ConstantOverride: class {
    constantOverrideCatalogList = async () => {
      apiState.catalogCalls += 1;

      if (apiState.failCatalog) {
        throw new Error("Admin недоступен");
      }

      return { data: { success: true, data: apiState.catalog } };
    };
    constantOverrideList = async () => ({
      data: { success: true, data: apiState.overrides },
    });
    constantOverrideCreate = api.create;
    constantOverrideValuePartialUpdate = api.updateValue;
    constantOverrideDelete = api.remove;
    constantOverrideDetail = vi.fn();
  },
}));

import ConstantsPage from "./ConstantsPage";

const entry = (overrides: Record<string, unknown> = {}) => ({
  key: "MARS_HTTP_TIMEOUT",
  value: "30",
  description: "Таймаут HTTP",
  csharpReference: "MARS.Shared.Constants.Platform.HttpConstants.Timeout",
  ...overrides,
});

const renderPage = () =>
  render(
    <Providers>
      <ConstantsPage />
    </Providers>
  );

const openEditor = async (key: string) => {
  fireEvent.click(
    await screen.findByRole("button", { name: `Изменить ${key}` })
  );

  const dialog = await screen.findByRole("dialog");

  return {
    dialog,
    input: within(dialog).getByLabelText("Значение переопределения"),
  };
};

const deferred = <T,>() => {
  let resolve!: (value: T) => void;
  const promise = new Promise<T>(res => {
    resolve = res;
  });

  return { promise, resolve };
};

type OperationResponse = {
  data: { success: boolean; message?: string };
};

describe("ConstantsPage", () => {
  beforeEach(() => {
    apiState.catalog = [
      entry({ overrideValue: "60" }),
      entry({
        key: "MARS_FEATURE_FLAG",
        value: "false",
        description: "Флаг функции",
        csharpReference: "MARS.Shared.Constants.FeatureFlags.Enabled",
      }),
      entry({
        key: "LEGACY_ORPHAN",
        value: undefined,
        description: "Старый ключ",
        overrideValue: "legacy-value",
        orphan: true,
      }),
    ];
    apiState.overrides = [
      {
        key: "MARS_HTTP_TIMEOUT",
        value: "60",
        updatedAt: "2026-01-02T10:00:00Z",
      },
      {
        key: "LEGACY_ORPHAN",
        value: "legacy-value",
        updatedAt: "2026-01-03T10:00:00Z",
      },
    ];
    apiState.catalogCalls = 0;
    apiState.failCatalog = false;
    api.create.mockReset();
    api.create.mockResolvedValue({
      data: { success: true, message: "Переопределение создано" },
    });
    api.updateValue.mockReset();
    api.updateValue.mockResolvedValue({
      data: { success: true, message: "Значение обновлено" },
    });
    api.remove.mockReset();
    api.remove.mockResolvedValue({
      data: { success: true, message: "Переопределение удалено" },
    });
  });

  it("загружает каталог и показывает счётчики и время обновления", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", { name: "Константы", level: 1 })
    ).toBeTruthy();
    expect(await screen.findByText("MARS_HTTP_TIMEOUT")).toBeTruthy();
    expect(screen.getByText("Всего: 3")).toBeTruthy();
    expect(screen.getByText("Переопределено: 2")).toBeTruthy();
    expect(screen.getByText(/Обновлено /)).toBeTruthy();

    const formatted = new Date("2026-01-02T10:00:00Z").toLocaleString("ru-RU");

    expect(screen.getAllByText(formatted).length).toBeGreaterThan(0);
  });

  it("ищет по ключу, описанию, C# и значению", async () => {
    renderPage();
    await screen.findByText("MARS_HTTP_TIMEOUT");

    const search = screen.getByLabelText("Поиск по константам");

    fireEvent.change(search, { target: { value: "флаг" } });
    expect(screen.getByText("MARS_FEATURE_FLAG")).toBeTruthy();
    expect(screen.queryByText("MARS_HTTP_TIMEOUT")).toBeNull();

    fireEvent.change(search, { target: { value: "HTTPCONSTANTS" } });
    expect(screen.getByText("MARS_HTTP_TIMEOUT")).toBeTruthy();
    expect(screen.queryByText("MARS_FEATURE_FLAG")).toBeNull();

    fireEvent.change(search, { target: { value: "legacy-value" } });
    expect(screen.getByText("LEGACY_ORPHAN")).toBeTruthy();
    expect(screen.queryByText("MARS_HTTP_TIMEOUT")).toBeNull();
  });

  it("фильтрует по статусу: переопределённые, по умолчанию, сироты", async () => {
    renderPage();
    await screen.findByText("MARS_HTTP_TIMEOUT");

    fireEvent.click(screen.getByText("Переопределённые (1)"));
    expect(screen.getByText("MARS_HTTP_TIMEOUT")).toBeTruthy();
    expect(screen.queryByText("MARS_FEATURE_FLAG")).toBeNull();
    expect(screen.queryByText("LEGACY_ORPHAN")).toBeNull();

    fireEvent.click(screen.getByText("По умолчанию (1)"));
    expect(screen.getByText("MARS_FEATURE_FLAG")).toBeTruthy();
    expect(screen.queryByText("MARS_HTTP_TIMEOUT")).toBeNull();

    fireEvent.click(screen.getByText("Сироты (1)"));
    expect(screen.getByText("LEGACY_ORPHAN")).toBeTruthy();
    expect(screen.queryByText("MARS_HTTP_TIMEOUT")).toBeNull();

    fireEvent.click(screen.getByText("Все (3)"));
    expect(screen.getByText("MARS_HTTP_TIMEOUT")).toBeTruthy();
    expect(screen.getByText("MARS_FEATURE_FLAG")).toBeTruthy();
    expect(screen.getByText("LEGACY_ORPHAN")).toBeTruthy();
  });

  it("создаёт переопределение через POST и перезапрашивает каталог", async () => {
    renderPage();

    const callsBefore = apiState.catalogCalls;
    const { input } = await openEditor("MARS_FEATURE_FLAG");

    expect(input).toHaveValue("");
    fireEvent.change(input, { target: { value: "true" } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.create).toHaveBeenCalledWith({
        key: "MARS_FEATURE_FLAG",
        value: "true",
        description: "Флаг функции",
      });
    });
    await waitFor(() => {
      expect(apiState.catalogCalls).toBeGreaterThan(callsBefore);
    });
    expect(await screen.findByText("Переопределение создано")).toBeTruthy();
  });

  it("обновляет значение существующего переопределения через PATCH", async () => {
    renderPage();

    const { input } = await openEditor("MARS_HTTP_TIMEOUT");

    expect(input).toHaveValue("60");
    fireEvent.change(input, { target: { value: "90" } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.updateValue).toHaveBeenCalledWith("MARS_HTTP_TIMEOUT", {
        value: "90",
      });
    });
  });

  it("не отправляет пустое значение", async () => {
    renderPage();

    const { input } = await openEditor("MARS_HTTP_TIMEOUT");

    fireEvent.change(input, { target: { value: " ".repeat(3) } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(
      await screen.findByText("Значение не может быть пустым")
    ).toBeTruthy();
    expect(api.updateValue).not.toHaveBeenCalled();
  });

  it("предупреждает, когда значение совпадает с умолчанием", async () => {
    renderPage();

    const { input } = await openEditor("MARS_FEATURE_FLAG");

    fireEvent.change(input, { target: { value: "false" } });

    expect(
      screen.getByText("Совпадает со значением по умолчанию")
    ).toBeTruthy();
  });

  it("сбрасывает переопределение через DELETE после подтверждения", async () => {
    renderPage();
    await screen.findByText("MARS_HTTP_TIMEOUT");

    fireEvent.click(
      screen.getByRole("button", { name: "Сбросить MARS_HTTP_TIMEOUT" })
    );
    fireEvent.click(await screen.findByRole("button", { name: "Сбросить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("MARS_HTTP_TIMEOUT");
    });
  });

  it("удаляет сироту через DELETE после подтверждения", async () => {
    renderPage();
    await screen.findByText("LEGACY_ORPHAN");

    fireEvent.click(
      screen.getByRole("button", { name: "Удалить LEGACY_ORPHAN" })
    );
    expect(
      await screen.findByText(
        "Ключа нет в .constants: переопределение будет удалено из базы."
      )
    ).toBeTruthy();
    fireEvent.click(await screen.findByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("LEGACY_ORPHAN");
    });
  });

  it("ошибка загрузки показывает retry и восстанавливается", async () => {
    apiState.failCatalog = true;
    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить константы")
    ).toBeTruthy();
    expect(screen.getAllByText("Admin недоступен").length).toBeGreaterThan(0);

    apiState.failCatalog = false;
    fireEvent.click(screen.getByRole("button", { name: "Повторить загрузку" }));

    expect(await screen.findByText("MARS_HTTP_TIMEOUT")).toBeTruthy();
  });

  it("пустой каталог показывает пустое состояние", async () => {
    apiState.catalog = [];
    apiState.overrides = [];
    renderPage();

    expect(
      await screen.findByText("В .constants нет ни одной константы")
    ).toBeTruthy();
  });

  it("ошибка сохранения не закрывает редактор и не теряет введённое значение", async () => {
    api.updateValue.mockRejectedValue(new Error("Сервер отказал"));
    renderPage();

    const { dialog, input } = await openEditor("MARS_HTTP_TIMEOUT");

    fireEvent.change(input, { target: { value: "77" } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Сервер отказал");
    });
    expect(
      within(dialog).getByLabelText("Значение переопределения")
    ).toHaveValue("77");
    expect(screen.getByRole("dialog")).toBeTruthy();
  });

  it("кнопка «Обновить» перезапрашивает каталог", async () => {
    renderPage();
    await screen.findByText("MARS_HTTP_TIMEOUT");

    const before = apiState.catalogCalls;

    fireEvent.click(screen.getByRole("button", { name: "Обновить" }));

    await waitFor(() => {
      expect(apiState.catalogCalls).toBeGreaterThan(before);
    });
  });

  it("блокирует сохранение, пока выполняется сброс той же строки", async () => {
    renderPage();
    await screen.findByText("MARS_HTTP_TIMEOUT");

    const pending = deferred<OperationResponse>();
    api.remove.mockReturnValue(pending.promise);

    fireEvent.click(
      screen.getByRole("button", { name: "Сбросить MARS_HTTP_TIMEOUT" })
    );
    fireEvent.click(await screen.findByRole("button", { name: "Сбросить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("MARS_HTTP_TIMEOUT");
    });

    const { dialog, input } = await openEditor("MARS_HTTP_TIMEOUT");
    fireEvent.change(input, { target: { value: "90" } });

    const saveButton = within(dialog).getByRole("button", {
      name: /Сохранить/,
    });
    const resetButton = within(dialog).getByRole("button", {
      name: /Сбросить/,
    });

    expect(saveButton).toHaveProperty("disabled", true);
    expect(resetButton).toHaveProperty("disabled", true);

    fireEvent.click(saveButton);
    expect(api.updateValue).not.toHaveBeenCalled();
    expect(api.create).not.toHaveBeenCalled();

    await act(async () => {
      pending.resolve({
        data: { success: true, message: "Переопределение удалено" },
      });
    });

    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
  });

  it("блокирует сброс, пока выполняется сохранение", async () => {
    renderPage();

    const { dialog, input } = await openEditor("MARS_HTTP_TIMEOUT");
    const pending = deferred<OperationResponse>();
    api.updateValue.mockReturnValue(pending.promise);

    fireEvent.change(input, { target: { value: "90" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.updateValue).toHaveBeenCalledWith("MARS_HTTP_TIMEOUT", {
        value: "90",
      });
    });

    const resetButton = within(dialog).getByRole("button", {
      name: /Сбросить/,
    });
    const saveButton = within(dialog).getByRole("button", {
      name: /Сохранить/,
    });

    expect(resetButton).toHaveProperty("disabled", true);
    expect(saveButton).toHaveProperty("disabled", true);

    fireEvent.click(resetButton);
    expect(api.remove).not.toHaveBeenCalled();
    expect(api.updateValue).toHaveBeenCalledTimes(1);

    await act(async () => {
      pending.resolve({
        data: { success: true, message: "Значение обновлено" },
      });
    });

    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
  });

  it("не закрывает редактор во время сохранения", async () => {
    renderPage();

    const { dialog, input } = await openEditor("MARS_HTTP_TIMEOUT");
    const pending = deferred<OperationResponse>();
    api.updateValue.mockReturnValue(pending.promise);

    fireEvent.change(input, { target: { value: "90" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.updateValue).toHaveBeenCalled();
    });

    const cancelButton = within(dialog).getByRole("button", {
      name: "Отмена",
    });
    expect(cancelButton).toHaveProperty("disabled", true);
    expect(document.querySelector(".ant-modal-close")).toBeNull();

    fireEvent.click(cancelButton);
    fireEvent.keyDown(document.body, { key: "Escape", code: "Escape" });
    fireEvent.keyDown(dialog, { key: "Escape", code: "Escape" });
    const mask = document.querySelector<HTMLElement>(".ant-modal-wrap");
    if (mask) {
      fireEvent.click(mask);
    }

    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(
      within(dialog).getByLabelText("Значение переопределения")
    ).toHaveValue("90");

    await act(async () => {
      pending.resolve({
        data: { success: true, message: "Значение обновлено" },
      });
    });

    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
  });

  it("позднее сохранение строки A не закрывает черновик строки B", async () => {
    renderPage();

    const { dialog, input } = await openEditor("MARS_HTTP_TIMEOUT");
    const pending = deferred<OperationResponse>();
    api.updateValue.mockReturnValue(pending.promise);

    fireEvent.change(input, { target: { value: "90" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.updateValue).toHaveBeenCalledWith("MARS_HTTP_TIMEOUT", {
        value: "90",
      });
    });

    fireEvent.click(
      screen.getByRole("button", { name: "Изменить MARS_FEATURE_FLAG" })
    );

    const switchedInput = within(screen.getByRole("dialog")).getByLabelText(
      "Значение переопределения"
    );
    expect(switchedInput).toHaveValue("");
    fireEvent.change(switchedInput, { target: { value: "true" } });

    await act(async () => {
      pending.resolve({
        data: { success: true, message: "Значение обновлено" },
      });
    });

    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(
      within(screen.getByRole("dialog")).getByLabelText(
        "Значение переопределения"
      )
    ).toHaveValue("true");
  });

  it("поздний сброс строки A не закрывает черновик строки B", async () => {
    renderPage();
    await screen.findByText("MARS_HTTP_TIMEOUT");

    const pending = deferred<OperationResponse>();
    api.remove.mockReturnValue(pending.promise);

    fireEvent.click(
      screen.getByRole("button", { name: "Сбросить MARS_HTTP_TIMEOUT" })
    );
    fireEvent.click(await screen.findByRole("button", { name: "Сбросить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("MARS_HTTP_TIMEOUT");
    });

    const { input } = await openEditor("MARS_FEATURE_FLAG");
    fireEvent.change(input, { target: { value: "true" } });

    await act(async () => {
      pending.resolve({
        data: { success: true, message: "Переопределение удалено" },
      });
    });

    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(
      within(screen.getByRole("dialog")).getByLabelText(
        "Значение переопределения"
      )
    ).toHaveValue("true");
  });
});
