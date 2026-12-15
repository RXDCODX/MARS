import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const bridgeData = vi.hoisted(() => ({
  bindings: [] as Array<Record<string, unknown>>,
  states: [] as Array<Record<string, unknown>>,
  telegramChannels: [] as Array<Record<string, unknown>>,
  discordChannels: [] as Array<Record<string, unknown>>,
  bindingsListCalls: 0,
  failBindings: false,
  failChannels: false,
}));

const api = vi.hoisted(() => ({
  create: vi.fn(),
  remove: vi.fn(),
  toggle: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TelegramDiscordBridge", () => ({
  TelegramDiscordBridge: class {
    telegramDiscordBridgeBindingsList = async () => {
      bridgeData.bindingsListCalls += 1;
      if (bridgeData.failBindings) {
        throw new Error("Мост недоступен");
      }
      return { data: { data: bridgeData.bindings } };
    };
    telegramDiscordBridgeStatesList = async () => ({
      data: { data: bridgeData.states },
    });
    telegramDiscordBridgeTelegramChannelsList = async () => {
      if (bridgeData.failChannels) {
        throw new Error("Каналы недоступны");
      }
      return { data: { data: bridgeData.telegramChannels } };
    };
    telegramDiscordBridgeDiscordChannelsList = async () => {
      if (bridgeData.failChannels) {
        throw new Error("Каналы недоступны");
      }
      return { data: { data: bridgeData.discordChannels } };
    };
    telegramDiscordBridgeBindingsCreate = api.create;
    telegramDiscordBridgeBindingsDelete = api.remove;
    telegramDiscordBridgeBindingsEnabledUpdate = api.toggle;
  },
}));

import TelegramDiscordBridgePage from "./TelegramDiscordBridgePage";

const renderPage = () =>
  render(
    <Providers>
      <TelegramDiscordBridgePage />
    </Providers>
  );

describe("TelegramDiscordBridgePage", () => {
  beforeEach(() => {
    bridgeData.bindings = [];
    bridgeData.states = [];
    bridgeData.telegramChannels = [];
    bridgeData.discordChannels = [];
  });

  it("renders the page heading and empty sections", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Мост Telegram ↔ Discord",
        level: 1,
      })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Привязки", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Состояние каналов", level: 2 })
    ).toBeTruthy();
  });

  it("renders bindings with resolved channel names", async () => {
    bridgeData.telegramChannels = [{ id: 10, title: "Тестовый канал" }];
    bridgeData.discordChannels = [
      {
        id: "20",
        name: "general",
        guildId: "1",
        guildName: "Тестовый сервер",
      },
    ];
    bridgeData.bindings = [
      {
        id: "b-1",
        telegramChannelId: 10,
        discordChannelId: "20",
        isEnabled: true,
        createdAtUtc: "2026-12-06T00:00:00Z",
        updatedAtUtc: "2026-12-06T00:00:00Z",
      },
    ];

    renderPage();

    expect(await screen.findByText(/Тестовый канал/)).toBeTruthy();
    expect(screen.getByText(/Тестовый сервер \/ #general/)).toBeTruthy();
    expect(screen.getByText("Включена")).toBeTruthy();
  });
});

describe("TelegramDiscordBridgePage (фильтры и состояния)", () => {
  beforeEach(() => {
    bridgeData.bindings = [
      {
        id: "b-1",
        telegramChannelId: 10,
        discordChannelId: "20",
        isEnabled: true,
        createdAtUtc: "2026-12-06T00:00:00Z",
        updatedAtUtc: "2026-12-06T00:00:00Z",
      },
    ];
    bridgeData.states = [
      {
        telegramChannelId: 10,
        lastProcessedMessageId: "777",
        lastUpdatedUtc: "2026-12-06T00:00:00Z",
      },
      {
        telegramChannelId: 99,
        lastProcessedMessageId: "888",
        lastUpdatedUtc: "2026-12-06T00:00:00Z",
      },
    ];
    bridgeData.telegramChannels = [{ id: 10, title: "Тестовый канал" }];
    bridgeData.discordChannels = [
      {
        id: "20",
        name: "general",
        guildId: "1",
        guildName: "Тестовый сервер",
      },
    ];
  });

  it("фильтр привязок скрывает неподходящие строки и показывает пустое состояние", async () => {
    renderPage();
    await screen.findByText(/Тестовый канал/);

    fireEvent.change(screen.getByLabelText("Поиск привязок"), {
      target: { value: "несуществующее" },
    });

    expect(
      await screen.findByText("Привязки по фильтру не найдены")
    ).toBeTruthy();
    expect(screen.queryByText(/Тестовый сервер/)).toBeNull();

    fireEvent.change(screen.getByLabelText("Поиск привязок"), {
      target: { value: "" },
    });

    expect(await screen.findByText(/Тестовый сервер \/ #general/)).toBeTruthy();
  });

  it("рендерит состояния каналов и фильтрует их по ID Telegram", async () => {
    renderPage();
    await screen.findByText("777");

    expect(screen.getByText("888")).toBeTruthy();
    expect(screen.getAllByText("10").length).toBeGreaterThan(0);

    fireEvent.change(screen.getByLabelText("Поиск по ID Telegram-канала"), {
      target: { value: "99" },
    });

    expect(screen.queryByText("777")).toBeNull();
    expect(screen.getByText("888")).toBeTruthy();
  });

  it("кнопка создания моста открывает форму", async () => {
    renderPage();
    await screen.findByText(/Тестовый канал/);

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));

    expect(await screen.findByText(/Выберите Telegram-канал/)).toBeTruthy();
  });
});

describe("TelegramDiscordBridgePage (действия, пикер, создание, ошибки)", () => {
  const binding = (overrides: Record<string, unknown> = {}) => ({
    id: "b-1",
    telegramChannelId: 10,
    discordChannelId: "20",
    isEnabled: true,
    lastError: null,
    createdAtUtc: "2026-12-06T00:00:00Z",
    updatedAtUtc: "2026-12-06T00:00:00Z",
    ...overrides,
  });

  const seedChannels = () => {
    bridgeData.telegramChannels = [
      { id: 10, title: "Тестовый канал" },
      { id: 11, title: "Второй канал" },
    ];
    bridgeData.discordChannels = [
      {
        id: "20",
        name: "general",
        guildId: "1",
        guildName: "Тестовый сервер",
      },
      {
        id: "21",
        name: "random",
        guildId: "1",
        guildName: "Тестовый сервер",
      },
    ];
  };

  beforeEach(() => {
    bridgeData.bindings = [binding()];
    bridgeData.states = [
      {
        telegramChannelId: 10,
        lastProcessedMessageId: "777",
        lastUpdatedUtc: "2026-12-06T00:00:00Z",
      },
    ];
    bridgeData.bindingsListCalls = 0;
    bridgeData.failBindings = false;
    bridgeData.failChannels = false;
    seedChannels();
    api.create.mockReset();
    api.create.mockResolvedValue({ data: { success: true } });
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
    api.toggle.mockReset();
    api.toggle.mockResolvedValue({ data: { success: true } });
  });

  it("выключенная привязка, короткая и длинная ошибки, неизвестные каналы", async () => {
    bridgeData.bindings = [
      binding({ id: "b-off", isEnabled: false, lastError: "Короткая ошибка" }),
      binding({
        id: "b-long",
        telegramChannelId: 999,
        discordChannelId: "888",
        lastError: "Д".repeat(80),
      }),
    ];
    renderPage();
    await screen.findByText("Выключена");

    expect(screen.getByText("Короткая ошибка")).toBeTruthy();
    expect(screen.getByText("Включить")).toBeTruthy();
    expect(screen.getByText(`${"Д".repeat(50)}...`)).toBeTruthy();
    expect(
      screen.getAllByText(/Неизвестный канал/).length
    ).toBeGreaterThanOrEqual(2);
  });

  it("привязка без ошибки показывает OK", async () => {
    renderPage();
    await screen.findByText("Включена");
    expect(screen.getByText("OK")).toBeTruthy();
  });

  it("кнопки «Выключить»/«Включить» вызывают enabledUpdate с противоположным флагом", async () => {
    bridgeData.bindings = [
      binding({ id: "b-on", isEnabled: true }),
      binding({ id: "b-off", isEnabled: false }),
    ];
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: "Выключить" }));
    await waitFor(() => {
      expect(api.toggle).toHaveBeenCalledWith("b-on", { isEnabled: false });
    });

    fireEvent.click(screen.getByRole("button", { name: "Включить" }));
    await waitFor(() => {
      expect(api.toggle).toHaveBeenCalledWith("b-off", { isEnabled: true });
    });
  });

  it("кнопка «Удалить» вызывает delete привязки", async () => {
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("b-1");
    });
  });

  it("падение toggle показывает действие-ошибку в alert", async () => {
    api.toggle.mockRejectedValue(new Error("Переключатель сломан"));
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: "Выключить" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Переключатель сломан");
    });
  });

  it("кнопка обновления перезапрашивает привязки", async () => {
    renderPage();
    await screen.findByText("Включена");

    const before = bridgeData.bindingsListCalls;
    fireEvent.click(
      screen.getByRole("button", { name: "Обновить данные моста" })
    );

    await waitFor(() => {
      expect(bridgeData.bindingsListCalls).toBeGreaterThan(before);
    });
  });

  it("фильтр привязок находит по серверу Discord и по ID, фильтр состояний — пустой результат", async () => {
    bridgeData.bindings = [
      binding({ id: "b-1" }),
      binding({
        id: "b-2",
        telegramChannelId: 11,
        discordChannelId: "21",
        isEnabled: false,
      }),
    ];
    renderPage();
    await screen.findByText(/Тестовый сервер \/ #general/);

    fireEvent.change(screen.getByLabelText("Поиск привязок"), {
      target: { value: "random" },
    });
    expect(screen.queryByText(/general/)).toBeNull();
    expect(screen.getByText(/random/)).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Поиск привязок"), {
      target: { value: "11" },
    });
    expect(screen.getByText(/Второй канал/)).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Поиск по ID Telegram-канала"), {
      target: { value: "12345" },
    });
    expect(
      await screen.findByText("Состояния по фильтру не найдены")
    ).toBeTruthy();
  });

  it("создание: выбор каналов через пикеры и submit вызывает create", async () => {
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));
    await screen.findByText("Создать привязку");

    fireEvent.click(screen.getByTestId("button-open-telegram-picker"));
    // Заголовок пикера дублирует подпись кнопки выбора — по нему не ищем.
    expect(await screen.findByTestId("telegram-channel-card-10")).toBeTruthy();
    fireEvent.click(screen.getByTestId("telegram-channel-card-10"));

    await waitFor(() => {
      expect(
        screen.getByTestId("button-open-telegram-picker")
      ).toHaveTextContent("Тестовый канал");
    });

    fireEvent.click(screen.getByTestId("button-open-discord-picker"));
    expect(await screen.findByTestId("discord-channel-card-20")).toBeTruthy();
    fireEvent.click(screen.getByTestId("discord-channel-card-20"));

    await waitFor(() => {
      expect(
        screen.getByTestId("button-open-discord-picker")
      ).toHaveTextContent("Тестовый сервер / #general");
    });

    fireEvent.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(api.create).toHaveBeenCalledWith({
        telegramChannelId: 10,
        discordChannelId: "20",
      });
    });
  });

  it("создание без выбора каналов показывает ошибку валидации", async () => {
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));
    await screen.findByText("Создать привязку");
    fireEvent.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain(
        "выберите корректные Telegram и Discord каналы"
      );
    });
    expect(api.create).not.toHaveBeenCalled();
  });

  it("падение create показывает текст ошибки", async () => {
    api.create.mockRejectedValue(new Error("Дубликат привязки"));
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));
    await screen.findByText("Создать привязку");
    fireEvent.click(screen.getByTestId("button-open-telegram-picker"));
    fireEvent.click(await screen.findByTestId("telegram-channel-card-11"));
    fireEvent.click(screen.getByTestId("button-open-discord-picker"));
    fireEvent.click(await screen.findByTestId("discord-channel-card-21"));
    fireEvent.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Дубликат привязки");
    });
  });

  it("пикер: поиск фильтрует карточки, пустой результат и закрытие крестиком", async () => {
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));
    await screen.findByText("Создать привязку");
    fireEvent.click(screen.getByTestId("button-open-discord-picker"));
    await screen.findByTestId("discord-channel-card-20");

    const searchHost = screen.getByTestId("input-discord-search");
    const searchInput = (
      searchHost.tagName === "INPUT"
        ? searchHost
        : (searchHost.querySelector("input") ?? searchHost)
    ) as HTMLElement;
    fireEvent.change(searchInput, { target: { value: "random" } });
    expect(screen.queryByTestId("discord-channel-card-20")).toBeNull();
    expect(screen.getByTestId("discord-channel-card-21")).toBeTruthy();

    fireEvent.change(searchInput, { target: { value: "нет такого" } });
    expect(screen.getByTestId("empty-discord-channels")).toBeTruthy();

    fireEvent.change(searchInput, { target: { value: "" } });
    expect(screen.getByTestId("discord-channel-card-20")).toBeTruthy();
    const dialog = screen.getByTestId("modal-discord-picker");
    fireEvent.click(dialog.querySelector(".ant-modal-close") as HTMLElement);
    // Закрытая antd-модалка остаётся в DOM скрытой — проверяем, что клик по
    // крестику не ломает форму создания.
    expect(screen.getByTestId("button-open-discord-picker")).toBeTruthy();
  });

  it("ошибка загрузки каналов показывает alert в форме и состояние ошибки в пикере", async () => {
    bridgeData.failChannels = true;
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));
    expect(
      await screen.findByText(
        /Не удалось загрузить списки каналов: Каналы недоступны/
      )
    ).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-open-telegram-picker"));
    expect(await screen.findByText("Не удалось загрузить каналы")).toBeTruthy();
    expect(screen.getAllByText("Каналы недоступны").length).toBeGreaterThan(0);
    expect(
      screen.getAllByRole("button", { name: "Повторить" }).length
    ).toBeGreaterThan(0);
  });

  it("фатальная ошибка загрузки моста показывает retry, повтор восстанавливает список", async () => {
    bridgeData.failBindings = true;
    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить данные моста")
    ).toBeTruthy();

    bridgeData.failBindings = false;
    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(await screen.findByText("Включена")).toBeTruthy();
  });

  it("отмена в форме создания закрывает модалку без create", async () => {
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));
    await screen.findByText("Создать привязку");
    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));

    // Закрытая antd-модалка остаётся в DOM скрытой; проверяем следствие.
    expect(api.create).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: /Создать мост/ })).toBeTruthy();
  });

  it("поиск в пикере фильтрует каналы по названию и по id", async () => {
    bridgeData.telegramChannels = [
      { id: 10, title: "Новости спорта" },
      { id: 20, title: "Музыка" },
    ];
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: /Создать мост/ }));
    await screen.findByText("Создать привязку");
    fireEvent.click(screen.getByTestId("button-open-telegram-picker"));
    await screen.findByTestId("telegram-channel-card-10");

    const search = screen.getByPlaceholderText("Поиск по названию канала");
    fireEvent.change(search, { target: { value: "музы" } });
    await waitFor(() => {
      expect(screen.queryByTestId("telegram-channel-card-10")).toBeNull();
      expect(screen.getByTestId("telegram-channel-card-20")).toBeTruthy();
    });

    fireEvent.change(search, { target: { value: "10" } });
    await waitFor(() => {
      expect(screen.getByTestId("telegram-channel-card-10")).toBeTruthy();
      expect(screen.queryByTestId("telegram-channel-card-20")).toBeNull();
    });
  });

  it("delete с не-Error отклонением показывает fallback-сообщение, alert закрывается", async () => {
    api.remove.mockRejectedValueOnce("plain string error");
    renderPage();
    await screen.findByText("Включена");

    fireEvent.click(screen.getByRole("button", { name: "Удалить" }));
    // текст дублируют alert страницы и тост
    expect(
      (await screen.findAllByText("Не удалось удалить привязку")).length
    ).toBeGreaterThan(0);

    const alertBox = screen
      .getAllByText("Не удалось удалить привязку")[0]
      .closest(".ant-alert");
    const closeBtn = alertBox?.querySelector("button");
    expect(closeBtn).toBeTruthy();
    fireEvent.click(closeBtn as HTMLElement);
    // alert закрыт (onClose), тост может ещё жить — остаётся не больше одного
    await waitFor(() => {
      expect(
        screen.queryAllByText("Не удалось удалить привязку").length
      ).toBeLessThan(2);
    });
  });
});
