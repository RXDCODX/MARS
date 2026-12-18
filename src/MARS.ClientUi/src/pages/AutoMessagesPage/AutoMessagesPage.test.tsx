import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import useEmotesStore from "@/shared/stores/emotesStore";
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
    list: vi.fn(async () => ({ data: { success: true, result: [...items] } })),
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
    useEmotesStore.setState({
      status: "ready",
      error: null,
      emotes: new Map(),
    });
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

  it("рендерит загруженные автосообщения и ID", async () => {
    api.items.push({ id: "auto-1", message: "Подпишись на канал" });

    renderPage();

    expect(await screen.findByText("Подпишись на канал")).toBeTruthy();
    expect(screen.getByText("ID: auto-1")).toBeTruthy();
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

  it("не отправляет пустое автосообщение и показывает ошибку", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("Автосообщения не найдены");

    await user.click(screen.getByRole("button", { name: "Создать" }));

    expect(api.create).not.toHaveBeenCalled();
    expect(
      screen.getAllByText("Текст сообщения не может быть пустым").length
    ).toBeGreaterThan(0);
  });

  it("блокирует сообщение длиннее 500 символов", async () => {
    renderPage();
    await screen.findByText("Автосообщения не найдены");

    fireEvent.change(textBox(), { target: { value: "a".repeat(501) } });

    expect(screen.getByText("501/500")).toBeTruthy();
    expect(screen.getByText(/Сообщение длиннее 500 символов/)).toBeTruthy();
    expect(screen.getByRole("button", { name: "Создать" })).toBeDisabled();
    expect(api.create).not.toHaveBeenCalled();
  });

  it("переводит форму в режим редактирования и сохраняет изменения", async () => {
    api.items.push({ id: "auto-2", message: "Старый текст" });
    const user = userEvent.setup();

    renderPage();
    await screen.findByText("Старый текст");

    await user.click(screen.getByRole("button", { name: "Изменить" }));

    expect(
      screen.getByRole("heading", { name: "Редактирование", level: 2 })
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

  it("ищет автосообщения по тексту", async () => {
    api.items.push(
      { id: "auto-1", message: "Подпишись на канал" },
      { id: "auto-2", message: "Крути рулетку" }
    );
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("Подпишись на канал");

    await user.type(screen.getByLabelText("Поиск по автосообщениям"), "рулет");

    expect(screen.queryByText("Подпишись на канал")).not.toBeInTheDocument();
    expect(screen.getByText("Крути рулетку")).toBeTruthy();

    await user.clear(screen.getByLabelText("Поиск по автосообщениям"));
    await user.type(
      screen.getByLabelText("Поиск по автосообщениям"),
      "нет такого"
    );
    expect(screen.getByText("По запросу ничего не найдено")).toBeTruthy();
    await user.click(screen.getByRole("button", { name: "Сбросить поиск" }));
    expect(screen.getByText("Подпишись на канал")).toBeTruthy();
  });

  it("рендерит эмодзи в списке и предпросмотре", async () => {
    api.items.push({ id: "auto-emoji", message: "Привет pepeLaugh" });
    useEmotesStore.setState({
      status: "ready",
      error: null,
      emotes: new Map([
        [
          "pepeLaugh",
          {
            provider: "7tv",
            scope: "channel",
            emoteId: "e1",
            name: "pepeLaugh",
            flags: 0,
            animated: false,
            zeroWidth: false,
            width: null,
            height: null,
            imageUrl: "/api/Twitch/emotes/7tv/channel/e1/image",
          },
        ],
      ]),
    });
    const user = userEvent.setup();
    renderPage();
    await screen.findByText(/Привет/);

    await user.type(textBox(), "Смайл pepeLaugh и :pepeLaugh:");

    const preview = screen.getByRole("region", {
      name: "Предпросмотр сообщения",
    });
    expect(preview.textContent).toContain("Смайл");
    expect(preview.textContent).toContain(" и ");
    expect(within(preview).getAllByAltText("pepeLaugh")).toHaveLength(2);
    expect(
      within(preview).getAllByAltText("pepeLaugh")[0].getAttribute("src")
    ).toBe("/api/Twitch/emotes/7tv/channel/e1/image");
  });

  it("удаляет автосообщение только после подтверждения в Popconfirm", async () => {
    api.items.push({ id: "auto-3", message: "Удалить меня" });
    const user = userEvent.setup();

    renderPage();
    await screen.findByText("Удалить меня");

    await user.click(screen.getByRole("button", { name: "Удалить" }));
    expect(api.remove).not.toHaveBeenCalled();

    await user.click(screen.getByRole("button", { name: "Отмена" }));
    expect(api.remove).not.toHaveBeenCalled();

    await user.click(screen.getByRole("button", { name: "Удалить" }));
    const confirmButtons = screen.getAllByRole("button", { name: "Удалить" });
    await user.click(confirmButtons.at(-1)!);

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("auto-3");
    });
    expect(await screen.findByText("Автосообщения не найдены")).toBeTruthy();
  });

  it("кнопка Обновить перезапрашивает список", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByRole("heading", {
      name: "Управление автосообщениями",
      level: 1,
    });
    const before = api.list.mock.calls.length;
    await user.click(screen.getByRole("button", { name: "Обновить" }));
    await waitFor(() => {
      expect(api.list.mock.calls.length).toBeGreaterThan(before);
    });
  });
});
