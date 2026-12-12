/* eslint-disable unicorn/filename-case -- имя файла повторяет PascalCase-компонент */
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

/**
 * Страница команд работает через сгенерированный клиент `Commands` из
 * `@/shared/api`. Мокается один класс, остальной модуль остаётся настоящим:
 * тесту нужны `Platform` и типы, и подмена всего модуля сломала бы импорт.
 */
const commandsData = vi.hoisted(() => ({
  user: [] as Array<Record<string, unknown>>,
  admin: [] as Array<Record<string, unknown>>,
  parameters: {} as Record<string, Array<Record<string, unknown>>>,
  execute: vi.fn(),
  parametersCall: vi.fn(),
  failAdmin: false,
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    Commands: class {
      commandsUserPlatformInfoList = async () => ({
        data: { data: commandsData.user },
      });
      commandsAdminPlatformInfoList = async () => {
        if (commandsData.failAdmin) {
          throw new Error("gateway недоступен");
        }
        return { data: { data: commandsData.admin } };
      };
      commandsParametersList = async (commandName: string) => {
        commandsData.parametersCall(commandName);
        return { data: { data: commandsData.parameters[commandName] ?? [] } };
      };
      commandsExecuteCreate = commandsData.execute;
    },
  };
});

import CommandsPage from "./CommandsPage";

const adminCommand = {
  commandName: "say",
  description: "Отправить сообщение в чат",
  isAdminCommand: true,
  availablePlatforms: ["Api", "Twitch"],
  aliases: [],
  parameters: [],
  visibility: "Public",
  supportsInline: false,
  supportsMediaInline: false,
  inlineTitle: "",
  inlineDescription: "",
};

const userCommand = {
  ...adminCommand,
  commandName: "roll",
  description: "Бросить кубик",
  isAdminCommand: false,
  availablePlatforms: ["Api"],
};

const renderPage = () =>
  render(
    <Providers>
      <CommandsPage />
    </Providers>
  );

describe("CommandsPage", () => {
  beforeEach(() => {
    commandsData.user = [];
    commandsData.admin = [];
    commandsData.parameters = {};
    commandsData.execute.mockReset();
    commandsData.execute.mockResolvedValue({
      data: { success: true, message: "Команда выполнена" },
    });
    commandsData.parametersCall.mockReset();
    commandsData.failAdmin = false;
    // jsdom не реализует scrollIntoView, а страница прокручивает панель
    // параметров после выбора команды.
    Element.prototype.scrollIntoView = vi.fn();
  });

  it("показывает загрузку, затем заголовок и команды активной вкладки", async () => {
    commandsData.user = [userCommand];
    commandsData.admin = [adminCommand];

    renderPage();

    expect(screen.getByText("Загрузка команд...")).toBeTruthy();

    expect(
      await screen.findByRole("heading", {
        name: "Выполнение команд",
        level: 1,
      })
    ).toBeTruthy();

    // По умолчанию открыта вкладка админских команд.
    expect(screen.getByText("/say")).toBeTruthy();
    expect(screen.queryByText("/roll")).toBeNull();
    expect(
      screen.getByRole("tab", { name: "Админские (1)" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("tab", { name: "Пользовательские (1)" })
    ).toBeInTheDocument();
  });

  it("переключает вкладку на пользовательские команды", async () => {
    commandsData.user = [userCommand];
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.click(screen.getByRole("tab", { name: "Пользовательские (1)" }));

    expect(screen.getByText("/roll")).toBeTruthy();
    expect(screen.queryByText("/say")).toBeNull();
  });

  it("фильтрует команды поиском и показывает пустой результат", async () => {
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.type(
      screen.getByRole("textbox", { name: "Поиск команд" }),
      "кубик"
    );

    expect(screen.getByText("Команды не найдены")).toBeTruthy();
    expect(screen.getByText("Найдено: 0")).toBeTruthy();

    await user.clear(screen.getByRole("textbox", { name: "Поиск команд" }));
    await user.type(
      screen.getByRole("textbox", { name: "Поиск команд" }),
      "say"
    );

    expect(screen.getByText("/say")).toBeTruthy();
    expect(screen.getByText("Найдено: 1")).toBeTruthy();
  });

  it("открывает параметры выбранной команды и выполняет её", async () => {
    commandsData.admin = [adminCommand];
    commandsData.parameters = {
      say: [
        {
          name: "text",
          description: "Текст сообщения",
          type: "String",
          required: true,
        },
      ],
    };
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.click(screen.getByText("/say"));

    expect(commandsData.parametersCall).toHaveBeenCalledWith("say");
    expect(await screen.findByText("Текст сообщения · String")).toBeTruthy();

    const parameterInput = screen.getByPlaceholderText("Текст сообщения");
    await user.type(parameterInput, "привет");

    // В карточке команды тоже есть кнопка «Выполнить»; панель параметров
    // добавляет вторую, и нажимать нужно именно её.
    const executeButtons = screen.getAllByRole("button", { name: "Выполнить" });
    await user.click(executeButtons.at(-1)!);

    await waitFor(() => {
      expect(commandsData.execute).toHaveBeenCalledWith("say", "привет");
    });
  });

  it("закрывает панель параметров по кнопке «Назад»", async () => {
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.click(screen.getByText("/say"));
    expect(
      await screen.findByText(
        "У команды нет параметров — её можно выполнить сразу."
      )
    ).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Назад" }));

    expect(
      screen.queryByText("У команды нет параметров — её можно выполнить сразу.")
    ).toBeNull();
  });

  it("показывает ошибку загрузки команд", async () => {
    commandsData.failAdmin = true;

    renderPage();

    expect(
      await screen.findByText("Ошибка при загрузке команд: gateway недоступен")
    ).toBeTruthy();
    // Ошибка не скрывает страницу: пользователь видит её рядом со списком,
    // а список остаётся доступным для повторной загрузки.
    expect(screen.getByText("Нет доступных команд")).toBeTruthy();
  });

  it("показывает статус download job по ответу fetch", async () => {
    const fetchMock = vi.fn(async () => ({
      json: async () => ({
        success: true,
        data: {
          stage: "Downloading",
          status: "Running",
          artifactSizeBytes: 2_000_000,
        },
      }),
    }));
    vi.stubGlobal("fetch", fetchMock);

    const user = userEvent.setup();
    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.type(screen.getByRole("textbox", { name: "Job ID" }), "job-1");
    await user.click(screen.getByRole("button", { name: "Статус" }));

    expect(await screen.findByText("Downloading")).toBeTruthy();
    expect(screen.getByText("Running")).toBeTruthy();
    expect(screen.getByText("2.00 МБ")).toBeTruthy();
    expect(fetchMock).toHaveBeenCalledWith(
      expect.stringContaining("/api/Commands/download-jobs/job-1")
    );

    vi.unstubAllGlobals();
  });
});
