import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  linkRulesList: vi.fn(),
  linkRulesCreate: vi.fn(),
  linkRulesUpdate: vi.fn(),
  linkRulesDelete: vi.fn(),
  linkRulesMasterEnabledUpdate: vi.fn(),
  linkRulesValidate: vi.fn(),
  telegramLinkRulesVariablesList: vi.fn(),
  telegramLinkRulesChatsList: vi.fn(),
  telegramLinkRulesPreviewCreate: vi.fn(),
  discordLinkRulesVariablesList: vi.fn(),
  discordLinkRulesChannelsList: vi.fn(),
  discordLinkRulesPreviewCreate: vi.fn(),
}));

vi.mock("@/shared/api/manual/linkRules", () => ({
  LinkRulesApi: class {
    linkRulesList = mocks.linkRulesList;
    linkRulesCreate = mocks.linkRulesCreate;
    linkRulesUpdate = mocks.linkRulesUpdate;
    linkRulesDelete = mocks.linkRulesDelete;
    linkRulesMasterEnabledUpdate = mocks.linkRulesMasterEnabledUpdate;
    linkRulesValidate = mocks.linkRulesValidate;
  },
  TelegramLinkRulesApi: class {
    telegramLinkRulesVariablesList = mocks.telegramLinkRulesVariablesList;
    telegramLinkRulesChatsList = mocks.telegramLinkRulesChatsList;
    telegramLinkRulesPreviewCreate = mocks.telegramLinkRulesPreviewCreate;
  },
  DiscordLinkRulesApi: class {
    discordLinkRulesVariablesList = mocks.discordLinkRulesVariablesList;
    discordLinkRulesChannelsList = mocks.discordLinkRulesChannelsList;
    discordLinkRulesPreviewCreate = mocks.discordLinkRulesPreviewCreate;
  },
}));

import LinkRulesPage from "./LinkRulesPage";

const renderPage = () =>
  render(
    <Providers>
      <LinkRulesPage />
    </Providers>
  );

const openCreateModal = async () => {
  fireEvent.click(screen.getByRole("button", { name: "Создать правило" }));
  await screen.findByRole("dialog");
};

describe("LinkRulesPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();

    mocks.linkRulesList.mockResolvedValue({
      data: { success: true, data: { masterEnabled: true, rules: [] } },
    });
    const variables = [
      {
        name: "url",
        description: "Адрес ссылки",
        example: "https://example.com/watch",
      },
    ];
    mocks.telegramLinkRulesVariablesList.mockResolvedValue({
      data: { success: true, data: variables },
    });
    mocks.discordLinkRulesVariablesList.mockResolvedValue({
      data: { success: true, data: variables },
    });
    mocks.linkRulesValidate.mockResolvedValue({
      data: { success: true, data: { isValid: true, errors: [] } },
    });
    mocks.linkRulesCreate.mockResolvedValue({
      data: { success: true, data: { id: "rule-1" } },
    });
  });

  it("renders the page heading and the empty state", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", { name: "Правила ссылок", level: 1 })
    ).toBeTruthy();
    expect(await screen.findByText("Правил пока нет")).toBeTruthy();
    expect(
      screen.getByRole("switch", { name: "Фича замены ссылок" })
    ).toBeTruthy();
  });

  it("says the feature is off when the saved switch is off", async () => {
    mocks.linkRulesList.mockResolvedValue({
      data: { success: true, data: { masterEnabled: false, rules: [] } },
    });

    renderPage();

    expect(await screen.findByText("Фича выключена")).toBeTruthy();
    expect(screen.queryByText("Фича включена")).toBeNull();
  });

  it("does not claim the feature is enabled before the state is known", async () => {
    mocks.linkRulesList.mockReturnValue(new Promise(() => {}));

    renderPage();

    expect(screen.getByText("Проверяем состояние...")).toBeTruthy();
    expect(screen.queryByText("Фича включена")).toBeNull();
  });

  it("does not claim the feature is enabled when loading fails", async () => {
    mocks.linkRulesList.mockRejectedValueOnce(new Error("network"));

    renderPage();

    await screen.findByText("Не удалось загрузить правила");
    expect(screen.queryByText("Фича включена")).toBeNull();
  });

  it("opens the rule form modal", async () => {
    renderPage();
    await screen.findByText("Правил пока нет");

    await openCreateModal();

    expect(screen.getByLabelText("Название")).toBeTruthy();
    expect(screen.getByLabelText("Regex-шаблон ссылки")).toBeTruthy();
    expect(screen.getByLabelText("Замена")).toBeTruthy();
  });

  it("highlights known and unknown variables in the replacement field", async () => {
    renderPage();
    await screen.findByText("Правил пока нет");
    await openCreateModal();

    await screen.findByText(/Адрес ссылки/);

    const replacement = screen.getByLabelText<HTMLTextAreaElement>("Замена");
    fireEvent.change(replacement, { target: { value: "{url} {unknownVar}" } });

    const highlight = screen.getByTestId("replacement-highlight");

    expect(highlight.querySelector('[data-kind="known"]')?.textContent).toBe(
      "{url}"
    );
    expect(highlight.querySelector('[data-kind="unknown"]')?.textContent).toBe(
      "{unknownVar}"
    );
    expect(screen.getByText(/Неизвестные переменные/)).toBeTruthy();
  });

  it("warns when a variable is missing on one of the selected platforms", async () => {
    const urlVariable = {
      name: "url",
      description: "Адрес ссылки",
      example: "https://example.com/watch",
    };
    mocks.telegramLinkRulesVariablesList.mockResolvedValue({
      data: {
        success: true,
        data: [
          urlVariable,
          {
            name: "firstName",
            description: "Имя отправителя",
            example: "Иван",
          },
        ],
      },
    });
    mocks.discordLinkRulesVariablesList.mockResolvedValue({
      data: { success: true, data: [urlVariable] },
    });

    renderPage();
    await screen.findByText("Правил пока нет");
    await openCreateModal();

    fireEvent.click(screen.getByRole("checkbox", { name: "Discord" }));
    await screen.findAllByText(/Адрес ссылки/);

    const replacement = screen.getByLabelText<HTMLTextAreaElement>("Замена");
    fireEvent.change(replacement, { target: { value: "{firstName} {url}" } });

    const highlight = screen.getByTestId("replacement-highlight");
    expect(highlight.querySelector('[data-kind="foreign"]')?.textContent).toBe(
      "{firstName}"
    );
    expect(highlight.querySelector('[data-kind="known"]')?.textContent).toBe(
      "{url}"
    );
    expect(
      await screen.findByText(
        /^\{firstName\} есть только у Telegram — на Discord правило будет пропущено$/
      )
    ).toBeTruthy();
    expect(screen.queryByText(/Неизвестные переменные/)).toBeNull();
  });

  it("creates a rule when the form is submitted", async () => {
    renderPage();
    await screen.findByText("Правил пока нет");
    await openCreateModal();

    fireEvent.change(screen.getByLabelText("Название"), {
      target: { value: "YouTube" },
    });
    fireEvent.change(screen.getByLabelText("Regex-шаблон ссылки"), {
      target: { value: String.raw`https?://\S+` },
    });
    fireEvent.change(screen.getByLabelText("Замена"), {
      target: { value: "{url}" },
    });
    fireEvent.click(
      within(screen.getByRole("dialog")).getByRole("button", {
        name: "Сохранить",
      })
    );

    await waitFor(() => {
      expect(mocks.linkRulesCreate).toHaveBeenCalledWith({
        name: "YouTube",
        order: 0,
        isEnabled: true,
        pattern: String.raw`https?://\S+`,
        replacement: "{url}",
        action: "Reply",
        platforms: ["Telegram"],
        chatScope: "All",
        ignoreBots: false,
        chats: [],
      });
    });
  });

  it("shows a save error once, inside the form", async () => {
    const saveError = "Правило с таким названием уже существует";
    mocks.linkRulesCreate.mockRejectedValueOnce(new Error(saveError));

    renderPage();
    await screen.findByText("Правил пока нет");
    await openCreateModal();

    fireEvent.change(screen.getByLabelText("Название"), {
      target: { value: "YouTube" },
    });
    fireEvent.change(screen.getByLabelText("Regex-шаблон ссылки"), {
      target: { value: String.raw`https?://\S+` },
    });
    fireEvent.change(screen.getByLabelText("Замена"), {
      target: { value: "{url}" },
    });
    fireEvent.click(
      within(screen.getByRole("dialog")).getByRole("button", {
        name: "Сохранить",
      })
    );

    const dialog = screen.getByRole("dialog");
    expect(await within(dialog).findByText(saveError)).toBeTruthy();

    await waitFor(() => {
      expect(screen.getAllByText(saveError)).toHaveLength(1);
    });
  });
});

describe("LinkRulesPage (строки, порядок, мастер-выключатель)", () => {
  const rule = (overrides: Record<string, unknown> = {}) => ({
    id: "rule-1",
    name: "YouTube",
    order: 0,
    isEnabled: true,
    pattern: "yt",
    replacement: "{url}",
    action: "Reply",
    platforms: ["Telegram"],
    chatScope: "All",
    ignoreBots: false,
    chats: [],
    ...overrides,
  });

  const secondRule = rule({
    id: "rule-2",
    name: "VK",
    order: 1,
    isEnabled: false,
    action: "DeleteAndPost",
    platforms: ["Telegram", "Discord"],
    chatScope: "Whitelist",
    chats: [{ platform: "Telegram", externalId: "1", title: "Чат" }],
  });

  const withRules = (rules: Array<Record<string, unknown>>) => {
    mocks.linkRulesList.mockResolvedValue({
      data: { success: true, data: { masterEnabled: true, rules } },
    });
  };

  const findPopconfirm = async () => {
    await waitFor(() => {
      expect(document.querySelector(".ant-popconfirm")).not.toBeNull();
    });
    return document.querySelector(".ant-popconfirm") as HTMLElement;
  };

  beforeEach(() => {
    vi.clearAllMocks();
    mocks.linkRulesList.mockResolvedValue({
      data: { success: true, data: { masterEnabled: true, rules: [] } },
    });
    mocks.linkRulesUpdate.mockResolvedValue({ data: { success: true } });
    mocks.linkRulesDelete.mockResolvedValue({ data: { success: true } });
    mocks.linkRulesMasterEnabledUpdate.mockResolvedValue({
      data: { success: true },
    });
    const variables = [
      { name: "url", description: "Адрес ссылки", example: "https://x" },
    ];
    mocks.telegramLinkRulesVariablesList.mockResolvedValue({
      data: { success: true, data: variables },
    });
    mocks.discordLinkRulesVariablesList.mockResolvedValue({
      data: { success: true, data: variables },
    });
    mocks.linkRulesValidate.mockResolvedValue({
      data: { success: true, data: { isValid: true, errors: [] } },
    });
  });

  it("рендерит все ветви строки: платформы, действие, область чатов, disabled порядка", async () => {
    withRules([
      rule({ platforms: [] }),
      secondRule,
      rule({
        id: "rule-3",
        name: "Twitch",
        order: 2,
        action: "DeleteElseReply",
        chatScope: "Blacklist",
        chats: [],
      }),
    ]);
    renderPage();

    expect(await screen.findByText("YouTube")).toBeTruthy();
    expect(screen.getByText("VK")).toBeTruthy();
    expect(screen.getByText("Ответ")).toBeTruthy();
    expect(screen.getByText("Удалить и заменить")).toBeTruthy();
    expect(screen.getByText("Удалить, иначе ответ")).toBeTruthy();
    expect(screen.getByText("Все чаты")).toBeTruthy();
    expect(screen.getByText("Белый список (1)")).toBeTruthy();
    expect(screen.getByText("Чёрный список (0)")).toBeTruthy();
    // Платформы второго правила — Telegram и Discord бейджами.
    expect(screen.getAllByText("Discord").length).toBeGreaterThan(0);

    const upFirst = screen.getByRole("button", {
      name: "Поднять правило «YouTube»",
    }) as HTMLButtonElement;
    const downLast = screen.getByRole("button", {
      name: "Опустить правило «Twitch»",
    }) as HTMLButtonElement;
    expect(upFirst.disabled).toBe(true);
    expect(downLast.disabled).toBe(true);
    expect(
      (
        screen.getByRole("button", {
          name: "Поднять правило «VK»",
        }) as HTMLButtonElement
      ).disabled
    ).toBe(false);
  });

  it("переключатель строки меняет isEnabled через update", async () => {
    withRules([rule()]);
    renderPage();
    await screen.findByText("YouTube");

    fireEvent.click(
      screen.getByRole("switch", { name: "Правило «YouTube» включено" })
    );

    await waitFor(() => {
      expect(mocks.linkRulesUpdate).toHaveBeenCalledWith(
        "rule-1",
        expect.objectContaining({ isEnabled: false })
      );
    });
  });

  it("поднятие правила меняет order у обоих соседей", async () => {
    withRules([rule(), secondRule]);
    renderPage();
    await screen.findByText("YouTube");

    fireEvent.click(
      screen.getByRole("button", { name: "Поднять правило «VK»" })
    );

    await waitFor(() => {
      expect(mocks.linkRulesUpdate).toHaveBeenCalledWith(
        "rule-2",
        expect.objectContaining({ order: 0 })
      );
      expect(mocks.linkRulesUpdate).toHaveBeenCalledWith(
        "rule-1",
        expect.objectContaining({ order: 1 })
      );
    });
  });

  it("опускание правила меняет order у обоих соседей", async () => {
    withRules([rule(), secondRule]);
    renderPage();
    await screen.findByText("YouTube");

    fireEvent.click(
      screen.getByRole("button", { name: "Опустить правило «YouTube»" })
    );

    await waitFor(() => {
      expect(mocks.linkRulesUpdate).toHaveBeenCalledWith(
        "rule-1",
        expect.objectContaining({ order: 1 })
      );
      expect(mocks.linkRulesUpdate).toHaveBeenCalledWith(
        "rule-2",
        expect.objectContaining({ order: 0 })
      );
    });
  });

  it("удаление через Popconfirm: отмена не удаляет, подтверждение удаляет", async () => {
    withRules([rule()]);
    renderPage();
    await screen.findByText("YouTube");

    fireEvent.click(screen.getByRole("button", { name: "Удалить" }));
    const popconfirm = await findPopconfirm();
    fireEvent.click(within(popconfirm).getByRole("button", { name: "Отмена" }));
    expect(mocks.linkRulesDelete).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Удалить" }));
    const popconfirm2 = await findPopconfirm();
    fireEvent.click(
      within(popconfirm2).getByRole("button", { name: "Удалить" })
    );

    await waitFor(() => {
      expect(mocks.linkRulesDelete).toHaveBeenCalledWith("rule-1");
    });
  });

  it("«Изменить» открывает модалку с заполненным правилом, «Отмена» закрывает", async () => {
    withRules([rule()]);
    renderPage();
    await screen.findByText("YouTube");

    fireEvent.click(screen.getByRole("button", { name: "Изменить" }));

    expect(await screen.findByText("Изменить правило")).toBeTruthy();
    expect(screen.getByLabelText("Название")).toHaveValue("YouTube");

    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));
    await waitFor(() => {
      expect(screen.queryByText("Изменить правило")).toBeNull();
    });
  });

  it("мастер-выключатель: переключение включает «Сохранить», сохранение обновляет статус", async () => {
    renderPage();
    expect(await screen.findByText("Фича включена")).toBeTruthy();

    const save = screen.getByRole("button", { name: "Сохранить" });
    expect(save).toBeDisabled();

    fireEvent.click(screen.getByRole("switch", { name: "Фича замены ссылок" }));
    expect(save).not.toBeDisabled();

    fireEvent.click(save);

    await waitFor(() => {
      expect(mocks.linkRulesMasterEnabledUpdate).toHaveBeenCalledWith({
        enabled: false,
      });
    });
    expect(await screen.findByText("Фича выключена")).toBeTruthy();
    expect(save).toBeDisabled();
  });

  it("кнопка обновления перезапрашивает список", async () => {
    renderPage();
    await screen.findByText("Правил пока нет");

    const before = mocks.linkRulesList.mock.calls.length;
    fireEvent.click(screen.getByRole("button", { name: "Обновить правила" }));

    await waitFor(() => {
      expect(mocks.linkRulesList.mock.calls.length).toBeGreaterThan(before);
    });
  });

  it("«Повторить» после ошибки загрузки перезапрашивает список", async () => {
    mocks.linkRulesList.mockRejectedValueOnce(new Error("network"));
    renderPage();

    await screen.findByText("Не удалось загрузить правила");
    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(await screen.findByText("Правил пока нет")).toBeTruthy();
  });
});
