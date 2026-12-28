/* eslint-disable unicorn/no-null -- DTO API Discord содержат null для отсутствующих значений */
import type { AxiosRequestConfig, AxiosResponse } from "axios";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  clearServiceApiKey,
  SERVICE_API_KEY_HEADER,
  setServiceApiKey,
} from "../serviceApiKey";
import {
  DISCORD_HEALTH_CHECK_RUN_TIMEOUT_MS,
  DISCORD_RECONNECT_TIMEOUT_MS,
  DiscordApi,
  type DiscordStatusResponse,
} from "./discord";

const statusResponse: DiscordStatusResponse = {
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
  lastHeartbeatLatencyMs: 42,
  reconnectAttempts: 0,
  nextReconnectAtUtc: null,
  healthCheckConfigured: true,
  healthCheckChannelId: "1234567890123456789",
  healthCheckState: "Succeeded",
  healthCheckLastRunAtUtc: "2026-12-28T10:04:00Z",
  healthCheckLastSuccessAtUtc: "2026-12-28T10:04:00Z",
  healthCheckLastLatencyMs: 120,
  healthCheckNextRunAtUtc: "2026-12-28T10:14:00Z",
  healthCheckConsecutiveFailures: 0,
  healthCheckLastError: null,
};

function installAdapter(
  api: DiscordApi,
  envelope: unknown,
  status = 200
): ReturnType<typeof vi.fn> {
  const adapter = vi.fn(
    async (config: AxiosRequestConfig): Promise<AxiosResponse> => ({
      data: JSON.stringify(envelope),
      status,
      statusText: "OK",
      headers: {},
      config: config as never,
    })
  );

  api.instance.defaults.adapter = adapter as never;
  return adapter;
}

function requestConfig(adapter: ReturnType<typeof vi.fn>): AxiosRequestConfig {
  return adapter.mock.calls[0][0] as AxiosRequestConfig;
}

function bodyOf(config: AxiosRequestConfig): unknown {
  return typeof config.data === "string"
    ? JSON.parse(config.data)
    : config.data;
}

describe("DiscordApi", () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    clearServiceApiKey();
    vi.restoreAllMocks();
  });

  it("читает статус через конверт DiscordOperationResult и шлёт X-Api-Key", async () => {
    setServiceApiKey("secret-key");
    const api = new DiscordApi();
    const adapter = installAdapter(api, {
      success: true,
      message: "Status retrieved",
      data: statusResponse,
    });

    const response = await api.discordStatus();

    expect(response.data.data).toEqual(statusResponse);
    const config = requestConfig(adapter);
    expect(config.url).toBe("/api/Discord/status");
    expect(String(config.method).toUpperCase()).toBe("GET");
    const headers = config.headers as unknown as {
      get?: (name: string) => unknown;
    };
    expect(headers.get?.(SERVICE_API_KEY_HEADER)).toBe("secret-key");
  });

  it("не шлёт X-Api-Key без сохранённого ключа", async () => {
    const api = new DiscordApi();
    const adapter = installAdapter(api, {
      success: true,
      message: "Status retrieved",
      data: statusResponse,
    });

    await api.discordStatus();

    const headers = requestConfig(adapter).headers as unknown as {
      get?: (name: string) => unknown;
    };
    expect(headers.get?.(SERVICE_API_KEY_HEADER)).toBeUndefined();
  });

  it("превращает success: false в ошибку с сообщением сервера", async () => {
    const api = new DiscordApi();
    installAdapter(api, {
      success: false,
      message: "Техканал не настроен",
      data: { state: "Disabled" },
    });

    await expect(api.discordHealthCheckRun()).rejects.toThrow(
      "Техканал не настроен"
    );
  });

  it("сохраняет и очищает канал: POST с JSON-телом строкой или null", async () => {
    const api = new DiscordApi();
    const adapter = installAdapter(api, {
      success: true,
      message: "Настройка техканала сохранена",
      data: {
        configured: true,
        channelId: "123",
        state: "Idle",
        consecutiveFailures: 0,
      },
    });

    await api.discordHealthCheckChannelSave({ channelId: "123" });
    await api.discordHealthCheckChannelSave({ channelId: null });

    const first = adapter.mock.calls[0][0] as AxiosRequestConfig;
    const second = adapter.mock.calls[1][0] as AxiosRequestConfig;
    expect(first.url).toBe("/api/Discord/health-check/channel");
    expect(String(first.method).toUpperCase()).toBe("POST");
    expect(bodyOf(first)).toEqual({ channelId: "123" });
    expect(bodyOf(second)).toEqual({ channelId: null });
  });

  it("задаёт клиентские таймауты для ручной проверки и реконнекта", async () => {
    const api = new DiscordApi();
    const adapter = installAdapter(api, {
      success: true,
      message: "ok",
      data: statusResponse,
    });

    await api.discordHealthCheckRun();
    await api.discordReconnect();

    const first = adapter.mock.calls[0][0] as AxiosRequestConfig;
    const second = adapter.mock.calls[1][0] as AxiosRequestConfig;
    expect(first.url).toBe("/api/Discord/health-check/run");
    expect(String(first.method).toUpperCase()).toBe("POST");
    expect(first.timeout).toBe(DISCORD_HEALTH_CHECK_RUN_TIMEOUT_MS);
    expect(second.url).toBe("/api/Discord/reconnect");
    expect(String(second.method).toUpperCase()).toBe("POST");
    expect(second.timeout).toBe(DISCORD_RECONNECT_TIMEOUT_MS);
  });
});
