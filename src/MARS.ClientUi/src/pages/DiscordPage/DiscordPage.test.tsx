/* eslint-disable unicorn/no-null -- DTO API Discord содержат null для отсутствующих значений */
import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  discordStatus: vi.fn(),
  discordHealthCheckChannelSave: vi.fn(),
  discordHealthCheckRun: vi.fn(),
  discordReconnect: vi.fn(),
  discordLinkRulesChannelsList: vi.fn(),
}));

vi.mock("@/shared/api/manual/discord", () => ({
  DiscordApi: class {
    discordStatus = mocks.discordStatus;
    discordHealthCheckChannelSave = mocks.discordHealthCheckChannelSave;
    discordHealthCheckRun = mocks.discordHealthCheckRun;
    discordReconnect = mocks.discordReconnect;
  },
}));

vi.mock("@/shared/api/manual/linkRules", () => ({
  DiscordLinkRulesApi: class {
    discordLinkRulesChannelsList = mocks.discordLinkRulesChannelsList;
  },
}));

import DiscordPage from "./DiscordPage";

const makeStatus = (overrides: Record<string, unknown> = {}) => ({
  isConnected: true,
  ttsRelay: {
    isVoiceRoutingEnabled: false,
    gatewayConnected: true,
    lavalinkConnected: true,
    ttsHubConnected: true,
    targetUserInChannel: false,
    botInChannel: false,
    lastError: null,
  },
  state: "Connected",
  lastConnectedAtUtc: "2026-12-28T10:00:00Z",
  lastDisconnectedAtUtc: null,
  disconnectReason: null,
  lastError: null,
  lastHeartbeatAtUtc: "2026-12-28T10:05:00Z",
  lastHeartbeatLatencyMs: 37,
  reconnectAttempts: 0,
  nextReconnectAtUtc: null,
  healthCheckConfigured: true,
  healthCheckChannelId: "100000000000000001",
  healthCheckState: "Succeeded",
  healthCheckLastRunAtUtc: "2026-12-28T10:04:00Z",
  healthCheckLastSuccessAtUtc: "2026-12-28T10:04:00Z",
  healthCheckLastLatencyMs: 120,
  healthCheckNextRunAtUtc: "2026-12-28T10:14:00Z",
  healthCheckConsecutiveFailures: 0,
  healthCheckLastError: null,
  ...overrides,
});

const statusResponse = (overrides: Record<string, unknown> = {}) => ({
  data: {
    success: true,
    message: "Status retrieved",
    data: makeStatus(overrides),
  },
});

const channels = [
  { id: "100000000000000001", title: "MARS / #general" },
  { id: "100000000000000002", title: "MARS / #alerts" },
  { id: "200000000000000001", title: "Other / #chat" },
];

const channelsResponse = (items: unknown[] = channels) => ({
  data: { success: true, message: "Channels retrieved", data: items },
});

function deferred<T>() {
  return Promise.withResolvers<T>();
}

const renderPage = () => renderWithProviders(<DiscordPage />);

describe("DiscordPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.discordStatus.mockResolvedValue(statusResponse());
    mocks.discordLinkRulesChannelsList.mockResolvedValue(channelsResponse());
    mocks.discordHealthCheckChannelSave.mockResolvedValue({
      data: {
        success: true,
        message: "Настройка техканала сохранена",
        data: {
          configured: true,
          channelId: "100000000000000001",
          state: "Idle",
          consecutiveFailures: 0,
        },
      },
    });
    mocks.discordHealthCheckRun.mockResolvedValue({
      data: {
        success: true,
        message: "Проверка техканала пройдена",
        data: {
          success: true,
          latencyMs: 87,
          error: null,
          status: {
            configured: true,
            channelId: "100000000000000001",
            state: "Succeeded",
            consecutiveFailures: 0,
          },
        },
      },
    });
    mocks.discordReconnect.mockResolvedValue({
      data: {
        success: true,
        message: "Discord gateway переподключён",
        data: makeStatus(),
      },
    });
  });

  it("показывает состояние gateway, проверки и сохранённый канал", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", { name: "Discord", level: 1 })
    ).toBeTruthy();
    expect(
      await screen.findByTestId("discord-gateway-state")
    ).toHaveTextContent("Подключено");

    const gateway = screen.getByTestId("discord-gateway-card");
    expect(gateway).toHaveTextContent("Соединение с Discord активно");
    expect(gateway).toHaveTextContent("Последнее подключение");
    expect(gateway).toHaveTextContent("Последний heartbeat");
    expect(gateway).toHaveTextContent("37 мс");
    expect(gateway).toHaveTextContent("Попытки переподключения");
    expect(gateway).toHaveTextContent("Следующий реконнект");

    const health = screen.getByTestId("discord-health-card");
    expect(health).toHaveTextContent("Успешно");
    expect(health).toHaveTextContent("100000000000000001");
    expect(health).toHaveTextContent("120 мс");
    expect(health).toHaveTextContent("Последний успех");
    expect(health).toHaveTextContent("Следующий запуск");
    expect(health).toHaveTextContent("Последовательных промахов");

    expect(screen.getByTestId("discord-current-channel")).toHaveTextContent(
      "100000000000000001"
    );
    expect(
      screen.getByLabelText<HTMLInputElement>("ID канала вручную").value
    ).toBe("100000000000000001");
  });

  it("показывает состояния загрузки статуса и каналов", () => {
    mocks.discordStatus.mockReturnValue(new Promise(() => {}));
    mocks.discordLinkRulesChannelsList.mockReturnValue(new Promise(() => {}));

    const { container } = renderPage();

    expect(screen.getByTestId("page-discord")).toBeTruthy();
    expect(screen.getByTestId("discord-gateway-card")).toBeTruthy();
    expect(screen.getByTestId("discord-health-card")).toBeTruthy();
    expect(
      container.querySelectorAll(".ant-skeleton").length
    ).toBeGreaterThanOrEqual(2);
    expect(screen.getAllByText("Загрузка каналов…").length).toBeGreaterThan(0);
    expect(
      screen.getByRole("button", { name: "Обновить статус" })
    ).toBeDisabled();
  });

  it("показывает ошибку загрузки статуса и повторяет запрос, оставляя каналы доступными", async () => {
    mocks.discordStatus
      .mockRejectedValueOnce(new Error("Сервер недоступен"))
      .mockResolvedValueOnce(statusResponse());

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить статус Discord")
    ).toBeTruthy();
    expect(screen.getByText("Сервер недоступен")).toBeTruthy();
    expect(screen.getByTestId("discord-channel-card")).toBeTruthy();
    expect(
      screen.getByLabelText<HTMLInputElement>("ID канала вручную")
    ).toBeEnabled();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(
      await screen.findByTestId("discord-gateway-state")
    ).toHaveTextContent("Подключено");
  });

  it("обновляет статус по кнопке и сохраняет данные при ошибке обновления", async () => {
    mocks.discordStatus
      .mockResolvedValueOnce(statusResponse())
      .mockRejectedValueOnce(new Error("Таймаут обновления"))
      .mockResolvedValueOnce(
        statusResponse({ state: "Reconnecting", isConnected: false })
      );

    renderPage();
    await screen.findByTestId("discord-gateway-state");

    fireEvent.click(screen.getByRole("button", { name: "Обновить статус" }));

    expect(
      await screen.findByText("Не удалось обновить статус Discord")
    ).toBeTruthy();
    expect(screen.getByText("Таймаут обновления")).toBeTruthy();
    expect(screen.getByTestId("discord-gateway-state")).toHaveTextContent(
      "Подключено"
    );

    fireEvent.click(
      screen.getAllByRole("button", { name: "Повторить" }).at(-1)!
    );

    await waitFor(() => {
      expect(screen.getByTestId("discord-gateway-state")).toHaveTextContent(
        "Переподключение"
      );
    });
  });

  it("показывает ошибку списка каналов и оставляет ручной ввод", async () => {
    mocks.discordLinkRulesChannelsList
      .mockRejectedValueOnce(new Error("Бот offline"))
      .mockResolvedValueOnce(channelsResponse());

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить каналы бота")
    ).toBeTruthy();
    expect(screen.getByTestId("discord-channels-error")).toHaveTextContent(
      "Бот offline"
    );
    expect(screen.getByTestId("discord-channels-error")).toHaveTextContent(
      "введите ID вручную"
    );
    expect(
      screen.getByLabelText<HTMLInputElement>("ID канала вручную")
    ).toBeEnabled();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    await waitFor(() => {
      expect(screen.queryByTestId("discord-channels-error")).toBeNull();
    });
  });

  it("показывает пустой список каналов и подсказывает ручной ввод", async () => {
    mocks.discordLinkRulesChannelsList.mockResolvedValue(channelsResponse([]));

    renderPage();

    expect(
      await screen.findByText(
        "Бот не видит текстовых каналов — введите ID вручную."
      )
    ).toBeTruthy();
  });

  it("показывает гильдии и каналы в выпадающем списке", async () => {
    renderPage();
    await screen.findByTestId("discord-channel-card");
    await waitFor(() => {
      expect(screen.queryByText("Загрузка каналов…")).toBeNull();
    });

    const combobox = screen.getByRole("combobox", {
      name: "Канал из списка",
    });
    fireEvent.mouseDown(combobox);

    const generalOptions = await screen.findAllByText("#general");
    expect(generalOptions.length).toBeGreaterThan(0);
    expect(screen.getAllByText("#alerts").length).toBeGreaterThan(0);
    expect(screen.getAllByText("#chat").length).toBeGreaterThan(0);
    expect(screen.getByText("MARS")).toBeTruthy();
    expect(screen.getByText("Other")).toBeTruthy();
  });

  it("валидирует ручной ID и сохраняет выбранный канал", async () => {
    mocks.discordStatus
      .mockResolvedValueOnce(
        statusResponse({
          healthCheckConfigured: false,
          healthCheckChannelId: null,
          healthCheckState: "Disabled",
        })
      )
      .mockResolvedValueOnce(
        statusResponse({ healthCheckChannelId: "9876543210123456789" })
      );
    mocks.discordHealthCheckChannelSave.mockResolvedValueOnce({
      data: {
        success: true,
        message: "Настройка техканала сохранена",
        data: { configured: true, channelId: "9876543210123456789" },
      },
    });

    renderPage();
    const input =
      await screen.findByLabelText<HTMLInputElement>("ID канала вручную");
    const save = screen.getByTestId("discord-save-channel");
    expect(save).toBeDisabled();

    fireEvent.change(input, { target: { value: "0" } });
    expect(screen.getByText("ID канала должен быть больше нуля.")).toBeTruthy();
    expect(save).toBeDisabled();

    fireEvent.change(input, { target: { value: "abc" } });
    expect(
      screen.getByText(
        "ID канала должен состоять только из цифр без пробелов и знаков."
      )
    ).toBeTruthy();
    expect(save).toBeDisabled();

    fireEvent.change(input, { target: { value: "99999999999999999999" } });
    expect(screen.getByText(/ID канала слишком большой/)).toBeTruthy();
    expect(save).toBeDisabled();

    fireEvent.change(input, {
      target: { value: " 9876543210123456789 " },
    });
    expect(save).toBeEnabled();

    fireEvent.click(save);

    await waitFor(() => {
      expect(mocks.discordHealthCheckChannelSave).toHaveBeenCalledWith({
        channelId: "9876543210123456789",
      });
    });
    expect(
      await screen.findByTestId("discord-channel-feedback")
    ).toHaveTextContent("Настройка техканала сохранена");
    expect(screen.getByTestId("discord-current-channel")).toHaveTextContent(
      "9876543210123456789"
    );
    expect(mocks.discordStatus.mock.calls.length).toBeGreaterThanOrEqual(2);
  });

  it("очищает техканал через null и обновляет статус", async () => {
    mocks.discordStatus
      .mockResolvedValueOnce(statusResponse())
      .mockResolvedValueOnce(
        statusResponse({
          healthCheckConfigured: false,
          healthCheckChannelId: null,
          healthCheckState: "Disabled",
        })
      );
    mocks.discordHealthCheckChannelSave.mockResolvedValueOnce({
      data: {
        success: true,
        message: "Техканал очищен — проверка выключена",
        data: { configured: false, channelId: null, state: "Disabled" },
      },
    });

    renderPage();
    await screen.findByTestId("discord-gateway-state");

    const clear = screen.getByTestId("discord-clear-channel");
    expect(clear).toBeEnabled();
    fireEvent.click(clear);

    await waitFor(() => {
      expect(mocks.discordHealthCheckChannelSave).toHaveBeenCalledWith({
        channelId: null,
      });
    });
    expect(
      await screen.findByTestId("discord-channel-feedback")
    ).toHaveTextContent("Техканал очищен — проверка выключена");
    await waitFor(() => {
      expect(screen.getByTestId("discord-current-channel")).toHaveTextContent(
        "не задан"
      );
    });
    expect(
      screen.getByLabelText<HTMLInputElement>("ID канала вручную").value
    ).toBe("");
  });

  it("сохраняет ошибку сохранения канала и снимает загрузку кнопки", async () => {
    const pending = deferred<unknown>();
    mocks.discordHealthCheckChannelSave.mockReturnValueOnce(pending.promise);

    renderPage();
    const save = await screen.findByTestId("discord-save-channel");
    await waitFor(() => expect(save).toBeEnabled());

    fireEvent.click(save);
    expect(save).toBeDisabled();
    expect(save.className).toContain("ant-btn-loading");

    pending.resolve({
      data: { success: true, message: "Сохранили", data: {} },
    });
    expect(
      await screen.findByTestId("discord-channel-feedback")
    ).toHaveTextContent("Сохранили");
    expect(save).toBeEnabled();

    mocks.discordHealthCheckChannelSave.mockRejectedValueOnce(
      new Error("Не удалось сохранить настройку")
    );
    fireEvent.click(screen.getByTestId("discord-save-channel"));
    expect(
      await screen.findByText("Не удалось сохранить настройку")
    ).toBeTruthy();
    expect(screen.getByTestId("discord-save-channel")).toBeEnabled();
  });

  it("запускает проверку: показывает загрузку, результат RTT и обновляет статус", async () => {
    const pending = deferred<unknown>();
    mocks.discordHealthCheckRun.mockReturnValueOnce(pending.promise);

    renderPage();
    const runButton = await screen.findByTestId("discord-health-run-button");
    await waitFor(() => expect(runButton).toBeEnabled());
    const statusCallsBefore = mocks.discordStatus.mock.calls.length;

    fireEvent.click(runButton);

    expect(runButton).toBeDisabled();
    expect(
      screen.getByText("Проверка выполняется… Это может занять до 35 секунд.")
    ).toBeTruthy();

    pending.resolve({
      data: {
        success: true,
        message: "Проверка техканала пройдена",
        data: {
          success: true,
          latencyMs: 87,
          error: null,
          status: { configured: true, state: "Succeeded" },
        },
      },
    });

    expect(
      await screen.findByTestId("discord-health-run-feedback")
    ).toHaveTextContent("Проверка пройдена, RTT 87 мс");
    expect(runButton).toBeEnabled();
    expect(mocks.discordStatus.mock.calls.length).toBeGreaterThan(
      statusCallsBefore
    );
  });

  it("показывает ошибку проверки и не оставляет кнопку заблокированной", async () => {
    mocks.discordHealthCheckRun.mockRejectedValueOnce(
      new Error("Техканал не настроен")
    );

    renderPage();
    const runButton = await screen.findByTestId("discord-health-run-button");
    await waitFor(() => expect(runButton).toBeEnabled());

    fireEvent.click(runButton);

    expect(
      await screen.findByTestId("discord-health-run-feedback")
    ).toHaveTextContent("Техканал не настроен");
    expect(runButton).toBeEnabled();
    expect(screen.queryByText("Проверка выполняется…")).toBeNull();
  });

  it("переподключает gateway: показывает загрузку, результат и обновляет статус", async () => {
    const pending = deferred<unknown>();
    mocks.discordReconnect.mockReturnValueOnce(pending.promise);

    renderPage();
    const reconnectButton = await screen.findByTestId(
      "discord-reconnect-button"
    );
    await waitFor(() => expect(reconnectButton).toBeEnabled());
    const statusCallsBefore = mocks.discordStatus.mock.calls.length;

    fireEvent.click(reconnectButton);

    expect(reconnectButton).toBeDisabled();
    expect(
      screen.getByText("Переподключение… Это может занять до 30 секунд.")
    ).toBeTruthy();

    pending.resolve({
      data: {
        success: true,
        message: "Discord gateway переподключён",
        data: makeStatus(),
      },
    });

    expect(
      await screen.findByTestId("discord-reconnect-feedback")
    ).toHaveTextContent("Discord gateway переподключён");
    expect(reconnectButton).toBeEnabled();
    expect(mocks.discordStatus.mock.calls.length).toBeGreaterThan(
      statusCallsBefore
    );
  });

  it("показывает ошибку переподключения и возвращает кнопку в работу", async () => {
    mocks.discordReconnect.mockRejectedValueOnce(
      new Error("Не удалось переподключить Discord gateway")
    );

    renderPage();
    const reconnectButton = await screen.findByTestId(
      "discord-reconnect-button"
    );
    await waitFor(() => expect(reconnectButton).toBeEnabled());

    fireEvent.click(reconnectButton);

    expect(
      await screen.findByTestId("discord-reconnect-feedback")
    ).toHaveTextContent("Не удалось переподключить Discord gateway");
    expect(reconnectButton).toBeEnabled();
  });

  it("показывает пустое состояние выключенной проверки и последнюю ошибку", async () => {
    mocks.discordStatus.mockResolvedValue(
      statusResponse({
        healthCheckConfigured: false,
        healthCheckChannelId: null,
        healthCheckState: "Disabled",
        healthCheckLastError: "Не удалось загрузить настройку из MARS.Settings",
      })
    );

    renderPage();

    expect(await screen.findByTestId("discord-health-state")).toHaveTextContent(
      "Выключена"
    );
    expect(
      screen.getByText(
        "Техканал не настроен — проверка выключена. Выберите канал в разделе «Технический канал» ниже."
      )
    ).toBeTruthy();
    expect(
      screen.getByText("Не удалось загрузить настройку из MARS.Settings")
    ).toBeTruthy();
    expect(screen.getByTestId("discord-health-run-button")).toBeEnabled();
  });
});
