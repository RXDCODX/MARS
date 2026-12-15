import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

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
  failParameters: false,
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
        if (commandsData.failParameters) {
          throw new Error("параметры недоступны");
        }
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

describe("CommandsPage (режим, типы параметров, ошибки, download job)", () => {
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
    commandsData.failParameters = false;
    Element.prototype.scrollIntoView = vi.fn();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("переключатель режима «Список»/«Сетка» меняет отображение и выбор работает в обоих", async () => {
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.click(screen.getByRole("button", { name: "Список" }));
    expect(screen.getByText("/say")).toBeTruthy();
    expect(screen.getByText("Админ")).toBeTruthy();

    await user.click(screen.getByText("/say"));
    expect(
      await screen.findByText(
        "У команды нет параметров — её можно выполнить сразу."
      )
    ).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Назад" }));
    await user.click(screen.getByRole("button", { name: "Сетка" }));
    expect(screen.getByText("/say")).toBeTruthy();
  });

  it("кнопка «Очистить» сбрасывает поисковый запрос", async () => {
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.type(
      screen.getByRole("textbox", { name: "Поиск команд" }),
      "zzz"
    );
    expect(screen.getByText("Команды не найдены")).toBeTruthy();

    await user.click(screen.getByRole("button", { name: /Очистить/ }));

    expect(screen.getByText("/say")).toBeTruthy();
    expect(screen.queryByText(/Найдено:/)).toBeNull();
  });

  it("поиск находит команду по описанию", async () => {
    commandsData.admin = [adminCommand];

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    fireEvent.change(screen.getByRole("textbox", { name: "Поиск команд" }), {
      target: { value: "сообщение" },
    });

    expect(screen.getByText("/say")).toBeTruthy();
    expect(screen.getByText("Найдено: 1")).toBeTruthy();
  });

  it("пустая вкладка пользователей показывает соответствующее пустое состояние", async () => {
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.click(screen.getByRole("tab", { name: "Пользовательские (0)" }));

    expect(screen.getByText("Нет доступных команд")).toBeTruthy();
    expect(screen.getByText(/нет пользовательских команд/)).toBeTruthy();
  });

  it("кнопка «Выполнить» на карточке открывает параметры команды", async () => {
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    await user.click(screen.getAllByRole("button", { name: "Выполнить" })[0]!);

    expect(commandsData.parametersCall).toHaveBeenCalledWith("say");
    expect(
      await screen.findByText(
        "У команды нет параметров — её можно выполнить сразу."
      )
    ).toBeTruthy();
  });

  it("параметры bool/int/double/string собираются в строку выполнения с дефолтами", async () => {
    commandsData.admin = [adminCommand];
    commandsData.parameters = {
      say: [
        {
          name: "text",
          description: "Текст",
          type: "String",
          required: false,
          defaultValue: "привет-значение",
        },
        {
          name: "count",
          description: "Количество",
          type: "Int",
          required: true,
        },
        {
          name: "ratio",
          description: "Коэффициент",
          type: "Double",
          required: false,
        },
        {
          name: "flag",
          description: "Флаг",
          type: "Bool",
          required: false,
        },
      ],
    };
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });
    await user.click(screen.getByText("/say"));

    expect(
      await screen.findByText(/по умолчанию: привет-значение/)
    ).toBeTruthy();

    const countInput = screen.getByPlaceholderText("Количество");
    await user.type(countInput, "3");
    fireEvent.blur(countInput);

    const ratioInput = screen.getByPlaceholderText("Коэффициент");
    await user.type(ratioInput, "1.5");
    fireEvent.blur(ratioInput);

    await user.click(screen.getByRole("checkbox", { name: "Флаг" }));

    const execute = screen
      .getAllByRole("button", { name: "Выполнить" })
      .at(-1)!;
    await user.click(execute);

    await waitFor(() => {
      expect(commandsData.execute).toHaveBeenCalledWith(
        "say",
        "привет-значение 3 1.5 true"
      );
    });
  });

  it("падение выполнения показывает ошибку, панель остаётся", async () => {
    commandsData.admin = [adminCommand];
    commandsData.execute.mockRejectedValue(new Error("команда упала"));
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });
    await user.click(screen.getByText("/say"));
    await screen.findByText(
      "У команды нет параметров — её можно выполнить сразу."
    );

    await user.click(
      screen.getAllByRole("button", { name: "Выполнить" }).at(-1)!
    );

    await waitFor(() => {
      expect(document.body.textContent).toContain(
        "Ошибка при выполнении команды: команда упала"
      );
    });
  });

  it("кнопка «Отменить» в панели параметров закрывает её", async () => {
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
    await screen.findByText("Текст сообщения · String");

    await user.click(screen.getByRole("button", { name: "Отменить" }));

    expect(screen.queryByText("Текст сообщения · String")).toBeNull();
  });

  it("падение загрузки параметров показывает ошибку", async () => {
    commandsData.admin = [adminCommand];
    commandsData.failParameters = true;
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });
    await user.click(screen.getByText("/say"));

    await waitFor(() => {
      expect(document.body.textContent).toContain(
        "Ошибка при загрузке параметров команды: параметры недоступны"
      );
    });
  });

  it("download job: ошибка payload и сетевая ошибка статуса", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    vi.stubGlobal(
      "fetch",
      vi.fn(async () => ({
        json: async () => ({
          success: false,
          errorMessage: "Задачи с таким ID нет",
        }),
      }))
    );
    await user.type(screen.getByRole("textbox", { name: "Job ID" }), "job-x");
    await user.click(screen.getByRole("button", { name: "Статус" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Задачи с таким ID нет");
    });

    vi.stubGlobal(
      "fetch",
      vi.fn(async () => {
        throw new Error("network down");
      })
    );
    await user.click(screen.getByRole("button", { name: "Статус" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain(
        "Ошибка при получении статуса"
      );
    });
  });

  it("download job: отмена с пустым ID не вызывает fetch, с ID — показывает результат с failureReason", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });

    const fetchMock = vi.fn(async () => ({
      json: async () => ({
        success: true,
        data: {
          stage: "Failed",
          status: "Cancelled",
          artifactSizeBytes: 0,
          failureReason: "Отменено пользователем",
        },
      }),
    }));
    vi.stubGlobal("fetch", fetchMock);

    await user.click(screen.getByRole("button", { name: "Отмена" }));
    expect(fetchMock).not.toHaveBeenCalled();

    await user.type(screen.getByRole("textbox", { name: "Job ID" }), "job-9");
    await user.click(screen.getByRole("button", { name: "Отмена" }));

    expect(await screen.findByText("Failed")).toBeTruthy();
    expect(screen.getByText("Cancelled")).toBeTruthy();
    expect(screen.getByText("Отменено пользователем")).toBeTruthy();
    expect(fetchMock).toHaveBeenCalledWith(
      expect.stringContaining("/download-jobs/job-9/cancel"),
      { method: "POST" }
    );
  });

  it("команда без параметров выполняется с пустой строкой ввода", async () => {
    commandsData.admin = [adminCommand];
    const user = userEvent.setup();

    renderPage();
    await screen.findByRole("heading", { name: "Выполнение команд", level: 1 });
    await user.click(screen.getByText("/say"));
    await screen.findByText(
      "У команды нет параметров — её можно выполнить сразу."
    );

    await user.click(
      screen.getAllByRole("button", { name: "Выполнить" }).at(-1)!
    );

    await waitFor(() => {
      expect(commandsData.execute).toHaveBeenCalledWith("say", "");
    });
  });
});
