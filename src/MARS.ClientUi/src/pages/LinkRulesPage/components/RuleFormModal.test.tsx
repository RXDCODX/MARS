import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import type { LinkRulesClients } from "../linkRulesUi";
import { RuleFormModal } from "./RuleFormModal";

function makeClients() {
  const validate = vi.fn(async () => ({
    data: { success: true, data: { isValid: true, errors: [] } },
  }));
  const telegramVariables = vi.fn(async () => ({
    data: {
      data: [
        { name: "url", description: "Адрес ссылки", example: "https://x" },
        { name: "firstName", description: "Имя", example: "Иван" },
      ],
    },
  }));
  const discordVariables = vi.fn(async () => ({
    data: {
      data: [
        { name: "url", description: "Адрес ссылки", example: "https://x" },
      ],
    },
  }));
  const telegramPreview = vi.fn(async () => ({
    data: { data: { links: ["https://example.com"], changed: true } },
  }));
  const discordPreview = vi.fn(async () => ({
    data: { data: { links: [], changed: false } },
  }));
  const clients = {
    rules: { linkRulesValidate: validate },
    telegram: {
      telegramLinkRulesVariablesList: telegramVariables,
      telegramLinkRulesPreviewCreate: telegramPreview,
      telegramLinkRulesChatsList: vi.fn(async () => ({ data: { data: [] } })),
    },
    discord: {
      discordLinkRulesVariablesList: discordVariables,
      discordLinkRulesPreviewCreate: discordPreview,
      discordLinkRulesChannelsList: vi.fn(async () => ({ data: { data: [] } })),
    },
  } as unknown as LinkRulesClients;
  return { clients, validate, telegramPreview, discordPreview };
}

function setup(
  props: {
    clients?: LinkRulesClients;
    rule?: never;
    onSubmit?: (request: unknown) => Promise<void>;
  } = {}
) {
  const made = makeClients();
  const onClose = vi.fn();
  const onSubmit = props.onSubmit ?? vi.fn(async () => {});
  render(
    <Providers>
      <RuleFormModal
        rule={props.rule}
        defaultOrder={5}
        clients={props.clients ?? made.clients}
        onClose={onClose}
        onSubmit={onSubmit as never}
      />
    </Providers>
  );
  return { ...made, onClose, onSubmit };
}

const fillValid = () => {
  fireEvent.change(screen.getByLabelText("Название"), {
    target: { value: "  YouTube  " },
  });
  fireEvent.change(screen.getByLabelText("Regex-шаблон ссылки"), {
    target: { value: String.raw`https?://\S+` },
  });
  fireEvent.change(screen.getByLabelText("Замена"), {
    target: { value: "{url}" },
  });
};

describe("RuleFormModal", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("рендерит заголовок создания и каталог переменных Telegram", async () => {
    setup();

    expect(screen.getByText("Новое правило")).toBeTruthy();
    expect(await screen.findByText("Адрес ссылки")).toBeTruthy();
    expect(screen.getByText("{firstName}")).toBeTruthy();
  });

  it("без названия показывает ошибку и не валидирует", async () => {
    const { validate, onSubmit } = setup();

    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("Укажите название правила")).toBeTruthy();
    expect(validate).not.toHaveBeenCalled();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("без шаблона показывает ошибку валидации шаблона", async () => {
    const { onSubmit } = setup();

    fireEvent.change(screen.getByLabelText("Название"), {
      target: { value: "Правило" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("Укажите regex-шаблон ссылки")).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("успешно сохраняет: триммит название и передаёт payload", async () => {
    const { validate, onSubmit } = setup();
    await screen.findByText("Адрес ссылки");

    fillValid();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(validate).toHaveBeenCalledWith({
        pattern: String.raw`https?://\S+`,
        replacement: "{url}",
      });
      expect(onSubmit).toHaveBeenCalledWith({
        name: "YouTube",
        order: 5,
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

  it("показывает серверные ошибки валидации и не сохраняет", async () => {
    const { validate, onSubmit } = setup();
    validate.mockResolvedValue({
      data: {
        data: { isValid: false, errors: ["Недопустимый regex"] },
      },
    } as never);
    await screen.findByText("Адрес ссылки");

    fillValid();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("Недопустимый regex")).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("показывает ошибку onSubmit внутри формы", async () => {
    const onSubmit = vi.fn(async () => {
      throw new Error("дубль имени");
    });
    setup({ onSubmit });
    await screen.findByText("Адрес ссылки");

    fillValid();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("дубль имени")).toBeTruthy();
  });

  it("кнопка «Вставить» добавляет переменную в замену", async () => {
    setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.click(
      screen.getByRole("button", { name: "Вставить переменную url" })
    );

    const replacement = screen.getByLabelText<HTMLTextAreaElement>("Замена");
    await waitFor(() => {
      expect(replacement.value).toContain("{url}");
    });
  });

  it("предпросмотр без текста просит ввести пример сообщения", async () => {
    setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));

    expect(await screen.findByText("Введите пример сообщения")).toBeTruthy();
  });

  it("предпросмотр показывает изменённые ссылки по платформе", async () => {
    const { telegramPreview } = setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.change(screen.getByLabelText("Regex-шаблон ссылки"), {
      target: { value: String.raw`https?://\S+` },
    });
    fireEvent.change(screen.getByLabelText("Пример сообщения"), {
      target: { value: "глянь https://example.com" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));

    await waitFor(() => {
      expect(telegramPreview).toHaveBeenCalledWith({
        pattern: String.raw`https?://\S+`,
        replacement: "",
        text: "глянь https://example.com",
      });
    });
    expect(await screen.findByText("Изменено")).toBeTruthy();
    expect(screen.getByText("https://example.com")).toBeTruthy();
  });

  it("редактирование существующего правила предзаполняет поля", async () => {
    const rule = {
      id: "r1",
      name: "Существующее",
      order: 2,
      isEnabled: false,
      pattern: "old-pattern",
      replacement: "new",
      action: "Reply",
      platforms: ["Telegram", "Discord"],
      chatScope: "All",
      ignoreBots: true,
      chats: [],
    } as never;
    setup({ rule });
    // Обе платформы выбраны: описание url встречается у Telegram и Discord.
    await screen.findAllByText("Адрес ссылки");

    expect(screen.getByText("Изменить правило")).toBeTruthy();
    expect(screen.getByLabelText("Название")).toHaveValue("Существующее");
    expect(screen.getByLabelText("Regex-шаблон ссылки")).toHaveValue(
      "old-pattern"
    );

    const dialog = screen.getByRole("dialog");
    expect(
      within(dialog).getByRole("switch", { name: "Игнорировать ботов" })
    ).toBeTruthy();
  });

  it("Отмена вызывает onClose", async () => {
    const { onClose } = setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));

    expect(onClose).toHaveBeenCalled();
  });
});

describe("RuleFormModal (порядок, платформы, чаты, превью-ошибки)", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("порядок и флаг ignoreBots уходят в payload", async () => {
    const { onSubmit } = setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.change(screen.getByLabelText("Порядок"), {
      target: { value: "9" },
    });
    fireEvent.click(screen.getByRole("switch", { name: "Игнорировать ботов" }));
    fillValid();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith(
        expect.objectContaining({ order: 9, ignoreBots: true })
      );
    });
  });

  it("снятие всех платформ показывает ошибку сохранения", async () => {
    const { onSubmit } = setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.click(screen.getByRole("checkbox", { name: "Telegram" }));
    fillValid();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(
      await screen.findByText("Выберите хотя бы одну платформу")
    ).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("область «Белый список» показывает пустой список чатов и уходит в payload", async () => {
    const { onSubmit } = setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.click(screen.getByRole("radio", { name: "Белый список" }));
    expect(await screen.findByText(/Чаты не выбраны/)).toBeTruthy();

    fillValid();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith(
        expect.objectContaining({ chatScope: "Whitelist" })
      );
    });
  });

  it("у существующего правила чаты можно убрать по одному", async () => {
    const rule = {
      id: "r1",
      name: "С чатом",
      order: 2,
      isEnabled: true,
      pattern: "p",
      replacement: "r",
      action: "Reply",
      platforms: ["Telegram"],
      chatScope: "Whitelist",
      ignoreBots: false,
      chats: [{ platform: "Telegram", externalId: "42", title: "Мой чат" }],
    } as never;
    setup({ rule });
    await screen.findByText("Адрес ссылки");

    expect(screen.getByText("Мой чат")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Убрать чат Мой чат" }));

    expect(await screen.findByText(/Чаты не выбраны/)).toBeTruthy();
    expect(screen.queryByText("Мой чат")).toBeNull();
  });

  it("снятие платформы отбрасывает её чаты", async () => {
    const rule = {
      id: "r1",
      name: "С чатами",
      order: 2,
      isEnabled: true,
      pattern: "p",
      replacement: "r",
      action: "Reply",
      platforms: ["Telegram", "Discord"],
      chatScope: "Whitelist",
      ignoreBots: false,
      chats: [
        { platform: "Telegram", externalId: "1", title: "Телеграм-чат" },
        { platform: "Discord", externalId: "2", title: "Дискорд-чат" },
      ],
    } as never;
    setup({ rule });
    await screen.findAllByText("Адрес ссылки");

    fireEvent.click(screen.getByRole("checkbox", { name: "Discord" }));

    await waitFor(() => {
      expect(screen.queryByText("Дискорд-чат")).toBeNull();
    });
    expect(screen.getByText("Телеграм-чат")).toBeTruthy();
  });

  it("предпросмотр без шаблона и с упавшим сервисом показывает ошибки", async () => {
    const made = makeClients();
    made.telegramPreview.mockRejectedValue(new Error("Превью недоступно"));
    setup({ clients: made.clients });
    await screen.findByText("Адрес ссылки");

    fireEvent.change(screen.getByLabelText("Пример сообщения"), {
      target: { value: "текст" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));
    expect(
      await screen.findByText("Сначала укажите regex-шаблон")
    ).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Regex-шаблон ссылки"), {
      target: { value: "p" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));
    expect(await screen.findByText("Превью недоступно")).toBeTruthy();
  });

  it("пустой ответ валидации трактуется как «шаблон не прошёл»", async () => {
    const made = makeClients();
    made.validate.mockResolvedValue({
      data: { data: null },
    } as never);
    const { onSubmit } = setup({ clients: made.clients });
    await screen.findByText("Адрес ссылки");

    fillValid();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("Шаблон не прошёл проверку")).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("вставка переменной в непустую замену добавляет через пробел", async () => {
    setup();
    await screen.findByText("Адрес ссылки");

    fireEvent.change(screen.getByLabelText("Замена"), {
      target: { value: "x" },
    });
    fireEvent.click(
      screen.getByRole("button", { name: "Вставить переменную url" })
    );

    const replacement = screen.getByLabelText<HTMLTextAreaElement>("Замена");
    await waitFor(() => {
      expect(replacement.value).toBe("x {url}");
    });
  });
});
