/* eslint-disable unicorn/no-null -- контракт API проверяет null как некорректное значение */
import { describe, expect, it, vi } from "vitest";

import {
  isVoiceActivationSettingsDto,
  VoiceActivationApi,
  VoiceActivationApiError,
  type VoiceActivationSettingsDto,
} from "./voiceActivation";

const settings: VoiceActivationSettingsDto = {
  globalCooldownSeconds: 5,
  perAlertCooldownSeconds: 30,
  transcriptWindowWords: 20,
  isPaused: false,
};

const stubClient = () => {
  const api = new VoiceActivationApi();
  const request = vi.fn();

  api.instance.request = request as never;

  return { api, request };
};

const captureError = async (promise: Promise<unknown>): Promise<unknown> => {
  try {
    await promise;
  } catch (error) {
    return error;
  }

  return undefined;
};

describe("VoiceActivationApi", () => {
  it("запрашивает настройки GET /api/Alerts/voice-activation/settings", async () => {
    const { api, request } = stubClient();
    const controller = new AbortController();

    request.mockResolvedValue({ data: settings });

    await expect(
      api.getSettings({ signal: controller.signal })
    ).resolves.toEqual(settings);
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Alerts/voice-activation/settings",
        method: "GET",
        signal: controller.signal,
        headers: { Accept: "application/json" },
      })
    );
  });

  it("сохраняет настройки PUT с JSON-телом", async () => {
    const { api, request } = stubClient();
    const body = {
      globalCooldownSeconds: 7,
      perAlertCooldownSeconds: 45,
      transcriptWindowWords: 25,
    };

    request.mockResolvedValue({ data: { ...settings, ...body } });

    await expect(api.updateSettings(body)).resolves.toMatchObject(body);
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Alerts/voice-activation/settings",
        method: "PUT",
        data: body,
        headers: {
          Accept: "application/json",
          "Content-Type": "application/json",
        },
      })
    );
  });

  it("ставит и снимает паузу POST /api/Alerts/voice-activation/pause", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: { ...settings, isPaused: true } });
    await expect(api.setPaused({ paused: true })).resolves.toMatchObject({
      isPaused: true,
    });
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Alerts/voice-activation/pause",
        method: "POST",
        data: { paused: true },
        headers: {
          Accept: "application/json",
          "Content-Type": "application/json",
        },
      })
    );

    request.mockResolvedValue({ data: { ...settings, isPaused: false } });
    await api.setPaused({ paused: false });
    expect(request).toHaveBeenLastCalledWith(
      expect.objectContaining({ data: { paused: false } })
    );
  });

  it("отправляет commit распознавания POST /api/Alerts/speech/commits", async () => {
    const { api, request } = stubClient();
    const body = {
      sessionId: "11111111-1111-1111-1111-111111111111",
      text: "привет мир",
    };

    request.mockResolvedValue({ data: "" });

    await expect(api.postSpeechCommit(body)).resolves.toBeUndefined();
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Alerts/speech/commits",
        method: "POST",
        data: body,
        headers: {
          Accept: "application/json",
          "Content-Type": "application/json",
        },
      })
    );
  });

  it("превращает ошибку HTTP и некорректный DTO в VoiceActivationApiError", async () => {
    const { api, request } = stubClient();

    request.mockRejectedValueOnce({
      response: { status: 503, data: { message: "Сервис недоступен" } },
    });
    const httpError = await captureError(api.getSettings());
    expect(httpError).toBeInstanceOf(VoiceActivationApiError);
    expect((httpError as VoiceActivationApiError).message).toBe(
      "Сервис недоступен"
    );
    expect((httpError as VoiceActivationApiError).status).toBe(503);

    request.mockRejectedValueOnce(new Error("Network Error"));
    const networkError = await captureError(api.getSettings());
    expect((networkError as VoiceActivationApiError).message).toBe(
      "Network Error"
    );

    request.mockRejectedValueOnce("oops");
    const fallbackError = await captureError(api.getSettings());
    expect((fallbackError as VoiceActivationApiError).message).toBe(
      "Не удалось выполнить запрос к сервису голосовой активации."
    );

    request.mockResolvedValueOnce({ data: { isPaused: "no" } });
    const invalidError = await captureError(api.getSettings());
    expect((invalidError as VoiceActivationApiError).message).toBe(
      "Сервис вернул некорректные настройки голосовой активации."
    );

    request.mockRejectedValueOnce(new Error("offline"));
    const commitError = await captureError(
      api.postSpeechCommit({ sessionId: "s", text: "t" })
    );
    expect((commitError as VoiceActivationApiError).message).toBe("offline");
  });

  it("валидирует DTO настроек", () => {
    expect(isVoiceActivationSettingsDto(settings)).toBe(true);
    expect(isVoiceActivationSettingsDto(null)).toBe(false);
    expect(isVoiceActivationSettingsDto({ ...settings, isPaused: 1 })).toBe(
      false
    );
    expect(
      isVoiceActivationSettingsDto({ ...settings, transcriptWindowWords: NaN })
    ).toBe(false);
  });
});
