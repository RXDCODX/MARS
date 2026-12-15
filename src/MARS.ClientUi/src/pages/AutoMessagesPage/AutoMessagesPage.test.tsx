import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

/**
 * `AutoMessages` — сгенерированный клиент из `@/shared/api`. Мокается класс,
 * а не весь модуль, чтобы типы и остальные экспорты остались настоящими.
 * Список после каждой мутации перезапрашивается, поэтому мок хранит состояние.
 */
const api = vi.hoisted(() => {
  const items: Array<{ id: string; message: string }> = [];

  return {
    items,
    list: vi.fn(async () => ({ data: { data: [...items] } })),
    create: vi.fn(async (payload: { message: string }) => {
      items.push({ id: `id-${items.length + 1}`, message: payload.message });
      return { data: { success: true, message: "Создано" } };
    }),
    update: vi.fn(async (id: string, payload: { message: string }) => {
      const item = items.find(entry => entry.id === id);
      if (item) {
        item.message = payload.message;
      }
      return { data: { success: true, message: "Сохранено" } };
    }),
    remove: vi.fn(async (id: string) => {
      const index = items.findIndex(entry => entry.id === id);
      if (index !== -1) {
        items.splice(index, 1);
      }
      return { data: { success: true, message: "Удалено" } };
    }),
  };
});

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    AutoMessages: class {
      autoMessagesList = api.list;
      autoMessagesCreate = api.create;
      autoMessagesUpdate = api.update;
      autoMessagesDelete = api.remove;
    },
  };
});

import AutoMessagesPage from "./AutoMessagesPage";

const renderPage = () =>
  render(
    <Providers>
      <AutoMessagesPage />
    </Providers>
  );

const textBox = () => screen.getByLabelText("Текст сообщения");

describe("AutoMessagesPage", () => {
  beforeEach(() => {
    api.items.length = 0;
    api.list.mockClear();
    api.create.mockClear();
    api.update.mockClear();
    api.remove.mockClear();
  });

  it("показывает заголовок и пустой список", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Управление автосообщениями",
        level: 1,
      })
    ).toBeTruthy();
    expect(await screen.findByText("Автосообщения не найдены")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Создать" })).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Обновить" })
    ).toBeInTheDocument();
  });

  it("рендерит загруженные автосообщения", async () => {
    api.items.push({ id: "auto-1", message: "Подпишись на канал" });

    renderPage();

    expect(await screen.findByText("Подпишись на канал")).toBeTruthy();
    expect(screen.getByText("auto-1")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Изменить" })
    ).toBeInTheDocument();
  });

  it("создаёт автосообщение и показывает его в списке", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("Автосообщения не найдены");

    await user.type(textBox(), "Новое автосообщение");
    await user.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(api.create).toHaveBeenCalledWith({
        message: "Новое автосообщение",
      });
    });
    expect(await screen.findByText("Новое автосообщение")).toBeTruthy();
  });

  it("не отправляет пустое автосообщение", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("Автосообщения не найдены");

    await user.click(screen.getByRole("button", { name: "Создать" }));

    expect(api.create).not.toHaveBeenCalled();
  });

  it("переводит форму в режим редактирования и сохраняет изменения", async () => {
    api.items.push({ id: "auto-2", message: "Старый текст" });
    const user = userEvent.setup();

    renderPage();
    await screen.findByText("Старый текст");

    await user.click(screen.getByRole("button", { name: "Изменить" }));

    expect(
      screen.getByRole("heading", { name: "Редактирование", level: 5 })
    ).toBeTruthy();
    expect(textBox()).toHaveValue("Старый текст");

    await user.clear(textBox());
    await user.type(textBox(), "Новый текст");
    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith("auto-2", {
        message: "Новый текст",
      });
    });
    expect(await screen.findByText("Новый текст")).toBeTruthy();
  });

  it("удаляет автосообщение только после подтверждения", async () => {
    api.items.push({ id: "auto-3", message: "Удалить меня" });
    const confirmMock = vi.spyOn(globalThis, "confirm");
    const user = userEvent.setup();

    renderPage();
    await screen.findByText("Удалить меня");

    confirmMock.mockReturnValueOnce(false);
    await user.click(screen.getByRole("button", { name: "Удалить" }));
    expect(api.remove).not.toHaveBeenCalled();

    confirmMock.mockReturnValueOnce(true);
    await user.click(screen.getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("auto-3");
    });
    expect(await screen.findByText("Автосообщения не найдены")).toBeTruthy();

    confirmMock.mockRestore();
  });

  it("кнопка Обновить перезапрашивает список", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("Управление автосообщениями");
    const before = api.list.mock.calls.length;
    await user.click(screen.getByRole("button", { name: "Обновить" }));
    await waitFor(() => {
      expect(api.list.mock.calls.length).toBeGreaterThan(before);
    });
  });
});
