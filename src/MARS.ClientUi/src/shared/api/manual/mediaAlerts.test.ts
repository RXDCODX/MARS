/* eslint-disable unicorn/no-null -- DTO API содержат null для отсутствующих значений */
import type { AxiosRequestConfig, AxiosResponse } from "axios";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  clearServiceApiKey,
  SERVICE_API_KEY_HEADER,
  setServiceApiKey,
} from "../serviceApiKey";
import type { ApiMediaInfo } from "../types/data-contracts";
import { MediaAlertsApi } from "./mediaAlerts";

const media = {
  id: "11111111-1111-1111-1111-111111111111",
  textInfo: {
    text: "Алерт",
    textColor: "#ffffff",
    triggerWord: "!alert",
    keyWordsColor: "#f7c948",
    keyWordSybmolDelimiter: "#",
  },
  fileInfo: {
    type: "Video",
    filePath: "Alerts/dante/dante.webm",
    isLocalFile: true,
    fileName: "dante.webm",
    extension: ".webm",
    isFileNotConvertable: false,
  },
  positionInfo: {
    isProportion: true,
    isResizeRequires: false,
    height: 100,
    width: 100,
    isRotated: false,
    rotation: 0,
    xCoordinate: 0,
    yCoordinate: 0,
    randomCoordinates: false,
    isVerticallCenter: true,
    isHorizontalCenter: true,
    isUseOriginalWidthAndHeight: false,
  },
  metaInfo: {
    twitchPointsCost: 10,
    twitchGuid: null,
    vip: false,
    displayName: "Данте",
    isLooped: false,
    isFreezeRequired: false,
    duration: 5,
    priority: "Normal",
    volume: 100,
    isEnabled: true,
    isVoiceActivationEnabled: true,
  },
  stylesInfo: { isBorder: false, isShowLetterbox: false },
} as unknown as ApiMediaInfo;

function installAdapter(
  api: MediaAlertsApi,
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

function bodyOf(config: AxiosRequestConfig): unknown {
  return typeof config.data === "string"
    ? JSON.parse(config.data)
    : config.data;
}

describe("MediaAlertsApi", () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    clearServiceApiKey();
    vi.restoreAllMocks();
  });

  it("отправляет медиа POST /api/Alerts/media-alerts с JSON-телом и X-Api-Key", async () => {
    setServiceApiKey("secret-key");
    const api = new MediaAlertsApi();
    const adapter = installAdapter(api, { success: true });

    await expect(api.sendMediaAlert(media)).resolves.toBeUndefined();

    const config = adapter.mock.calls[0][0] as AxiosRequestConfig;
    expect(config.url).toBe("/api/Alerts/media-alerts");
    expect(String(config.method).toUpperCase()).toBe("POST");
    expect(bodyOf(config)).toEqual(media);
    const headers = config.headers as unknown as {
      get?: (name: string) => unknown;
    };
    expect(headers.get?.(SERVICE_API_KEY_HEADER)).toBe("secret-key");
  });

  it("превращает success: false в ошибку с сообщением сервера", async () => {
    const api = new MediaAlertsApi();
    installAdapter(api, {
      success: false,
      errorMessage: "Медиа не найдено",
      statusCode: 404,
    });

    await expect(api.sendMediaAlert(media)).rejects.toThrow("Медиа не найдено");
  });
});
