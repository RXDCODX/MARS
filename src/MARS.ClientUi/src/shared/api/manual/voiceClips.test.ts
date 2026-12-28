/* eslint-disable unicorn/no-null -- контракт API использует null для отсутствующих полей */
import { describe, expect, it, vi } from "vitest";

import {
  isVoiceClipHistoryEntryDto,
  isVoiceClipNotificationTestResponse,
  isVoiceClipNotificationTestResultDto,
  isVoiceClipsCooldownError,
  isVoiceClipSettingsDto,
  isVoiceClipTriggerResponse,
  type VoiceClipHistoryEntryDto,
  VoiceClipsApi,
  VoiceClipsApiError,
  type VoiceClipSettingsDto,
  type VoiceClipTriggerResponse,
} from "./voiceClips";

const settings: VoiceClipSettingsDto = {
  phrases: ["привет мир"],
  language: "ru",
  cooldownSeconds: 60,
  sensitivity: 70,
  lastAutoTriggeredAtUtc: null,
  cooldownRemainingSeconds: 0,
  notifyTwitchChat: true,
  notifyTelegram: false,
  twitchNotificationTemplate: "Клип: {clipUrl}",
  telegramNotificationTemplate: "Новый клип: {phrase}",
};

const entry: VoiceClipHistoryEntryDto = {
  id: "11111111-1111-1111-1111-111111111111",
  createdAtUtc: "2026-12-28T10:00:00Z",
  phrase: "привет мир",
  source: "auto",
  status: "creating",
  twitchClipId: null,
  editUrl: "https://clips.twitch.tv/edit/1",
  clipUrl: null,
  error: null,
};

const triggerResponse: VoiceClipTriggerResponse = {
  entry,
  cooldownRemainingSeconds: 60,
};

const stubClient = () => {
  const api = new VoiceClipsApi();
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

describe("VoiceClipsApi", () => {
  it("запрашивает настройки GET /api/Twitch/voice-clips/settings", async () => {
    const { api, request } = stubClient();
    const controller = new AbortController();

    request.mockResolvedValue({ data: settings });

    await expect(
      api.getSettings({ signal: controller.signal })
    ).resolves.toEqual(settings);
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Twitch/voice-clips/settings",
        method: "GET",
        signal: controller.signal,
        headers: { Accept: "application/json" },
      })
    );
  });

  it("сохраняет настройки PUT с JSON-телом", async () => {
    const { api, request } = stubClient();
    const body = {
      phrases: ["привет мир", "вторая фраза"],
      language: "en" as const,
      cooldownSeconds: 90,
      sensitivity: 80,
      notifyTwitchChat: true,
      notifyTelegram: true,
      twitchNotificationTemplate: "Twitch {phrase}",
      telegramNotificationTemplate: "Telegram {clipUrl}",
    };

    request.mockResolvedValue({ data: { ...settings, ...body } });

    await expect(api.updateSettings(body)).resolves.toMatchObject(body);
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Twitch/voice-clips/settings",
        method: "PUT",
        data: body,
        headers: {
          Accept: "application/json",
          "Content-Type": "application/json",
        },
      })
    );
  });

  it("запускает триггер POST /trigger и возвращает запись с кулдауном", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: triggerResponse });

    await expect(
      api.trigger({ phrase: "привет мир", source: "auto" })
    ).resolves.toEqual(triggerResponse);
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Twitch/voice-clips/trigger",
        method: "POST",
        data: { phrase: "привет мир", source: "auto" },
      })
    );
  });

  it("сбрасывает кулдаун POST /cooldown/reset", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: settings });

    await api.resetCooldown();
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Twitch/voice-clips/cooldown/reset",
        method: "POST",
      })
    );
  });

  it("загружает историю с лимитом и запись по id", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValueOnce({ data: [entry] });
    request.mockResolvedValueOnce({ data: entry });

    await expect(api.getHistory(50)).resolves.toEqual([entry]);
    await expect(api.getHistoryEntry(entry.id)).resolves.toEqual(entry);

    expect(request.mock.calls[0][0]).toMatchObject({
      url: "/api/Twitch/voice-clips/history",
      method: "GET",
      params: { limit: 50 },
    });
    expect(request.mock.calls[1][0]).toMatchObject({
      url: `/api/Twitch/voice-clips/history/${entry.id}`,
      method: "GET",
    });
  });

  it("превращает 409 кулдауна в VoiceClipsApiError с остатком", async () => {
    const { api, request } = stubClient();
    const conflict = {
      response: {
        status: 409,
        data: {
          error: "cooldown",
          cooldownRemainingSeconds: 42,
          message: "Кулдаун ещё не истёк.",
        },
      },
    };

    request.mockRejectedValue(conflict);

    const caught = await captureError(
      api.trigger({ phrase: "привет мир", source: "auto" })
    );

    expect(caught).toBeInstanceOf(VoiceClipsApiError);
    const apiError = caught as VoiceClipsApiError;
    expect(apiError.status).toBe(409);
    expect(apiError.body).toEqual(conflict.response.data);
    expect(apiError.message).toBe("Кулдаун ещё не истёк.");
    expect(apiError.cooldownRemainingSeconds).toBe(42);
    expect(apiError.isCooldown).toBe(true);
    expect(isVoiceClipsCooldownError(apiError)).toBe(true);
  });

  it("достаёт сообщение из 400 { error } и задаёт статус", async () => {
    const { api, request } = stubClient();

    request.mockRejectedValue({
      response: { status: 400, data: { error: "Слишком много фраз." } },
    });

    const caught = await captureError(
      api.updateSettings({
        phrases: [],
        language: "ru",
        cooldownSeconds: 60,
        sensitivity: 70,
        notifyTwitchChat: false,
        notifyTelegram: false,
        twitchNotificationTemplate: "",
        telegramNotificationTemplate: "",
      })
    );

    expect(caught).toBeInstanceOf(VoiceClipsApiError);
    expect((caught as VoiceClipsApiError).status).toBe(400);
    expect((caught as VoiceClipsApiError).message).toBe("Слишком много фраз.");
    expect((caught as VoiceClipsApiError).cooldownRemainingSeconds).toBe(
      undefined
    );
    expect((caught as VoiceClipsApiError).isCooldown).toBe(false);
  });

  it("обрабатывает 404 записи истории и сетевую ошибку", async () => {
    const { api, request } = stubClient();

    request
      .mockRejectedValueOnce({
        response: { status: 404, data: { error: "Запись не найдена." } },
      })
      .mockRejectedValueOnce(new Error("Network Error"));

    const notFound = await captureError(api.getHistoryEntry("missing"));
    const network = await captureError(api.getSettings());

    expect(notFound).toBeInstanceOf(VoiceClipsApiError);
    expect((notFound as VoiceClipsApiError).status).toBe(404);
    expect((notFound as VoiceClipsApiError).message).toBe("Запись не найдена.");
    expect(network).toBeInstanceOf(VoiceClipsApiError);
    expect((network as VoiceClipsApiError).status).toBeUndefined();
    expect((network as VoiceClipsApiError).message).toBe("Network Error");
  });

  it("отклоняет некорректный ответ настроек вместо падения страницы", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: { success: true, result: [] } });

    await expect(api.getSettings()).rejects.toMatchObject({
      name: "VoiceClipsApiError",
      message: "Сервис вернул некорректные настройки голосовых клипов.",
    });
  });

  it("отправляет тестовое уведомление POST /notifications/test", async () => {
    const { api, request } = stubClient();
    const body = {
      notifyTwitchChat: true,
      notifyTelegram: true,
      twitchNotificationTemplate: "Клип: {clipUrl}",
      telegramNotificationTemplate: "<b>{phrase}</b>",
    };
    const response = {
      results: [
        { channel: "twitch", success: true, message: "Отправлено в чат." },
        { channel: "telegram", success: false, message: "Бот недоступен." },
      ],
    };
    const controller = new AbortController();

    request.mockResolvedValue({ data: response });

    await expect(
      api.testNotification(body, { signal: controller.signal })
    ).resolves.toEqual(response);
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/Twitch/voice-clips/notifications/test",
        method: "POST",
        data: body,
        signal: controller.signal,
        headers: {
          Accept: "application/json",
          "Content-Type": "application/json",
        },
      })
    );
  });

  it("принимает частичный успех и неизвестный канал в тестовом уведомлении", async () => {
    const { api, request } = stubClient();
    const response = {
      results: [
        { channel: "twitch", success: true, message: "Отправлено в чат." },
        { channel: "telegram", success: false, message: "Бот недоступен." },
        { channel: "sms", success: true, message: "Отправлено SMS." },
      ],
    };

    expect(isVoiceClipNotificationTestResponse(response)).toBe(true);
    expect(
      isVoiceClipNotificationTestResultDto({
        channel: "sms",
        success: true,
        message: "Отправлено SMS.",
      })
    ).toBe(true);

    request.mockResolvedValue({ data: response });

    await expect(
      api.testNotification({
        notifyTwitchChat: true,
        notifyTelegram: true,
        twitchNotificationTemplate: "{phrase}",
        telegramNotificationTemplate: "{clipUrl}",
      })
    ).resolves.toEqual(response);
  });

  it("возвращает 400 { error } тестового уведомления как VoiceClipsApiError", async () => {
    const { api, request } = stubClient();

    request.mockRejectedValue({
      response: {
        status: 400,
        data: { error: "Выберите хотя бы один канал." },
      },
    });

    const caught = await captureError(
      api.testNotification({
        notifyTwitchChat: false,
        notifyTelegram: false,
        twitchNotificationTemplate: "",
        telegramNotificationTemplate: "",
      })
    );

    expect(caught).toBeInstanceOf(VoiceClipsApiError);
    expect((caught as VoiceClipsApiError).status).toBe(400);
    expect((caught as VoiceClipsApiError).message).toBe(
      "Выберите хотя бы один канал."
    );
  });

  it("отклоняет битый и HTML ответ тестового уведомления", async () => {
    const { api, request } = stubClient();
    const body = {
      notifyTwitchChat: true,
      notifyTelegram: false,
      twitchNotificationTemplate: "{phrase}",
      telegramNotificationTemplate: "",
    };

    request.mockResolvedValueOnce({ data: "<html>fallback</html>" });
    request.mockResolvedValueOnce({ data: { results: "nope" } });
    request.mockResolvedValueOnce({
      data: { results: [{ channel: "twitch", success: "yes", message: 1 }] },
    });

    await expect(api.testNotification(body)).rejects.toMatchObject({
      name: "VoiceClipsApiError",
      message: "Сервис вернул некорректный ответ на тестовое уведомление.",
    });
    await expect(api.testNotification(body)).rejects.toBeInstanceOf(
      VoiceClipsApiError
    );
    await expect(api.testNotification(body)).rejects.toBeInstanceOf(
      VoiceClipsApiError
    );
  });

  it("отклоняет примитивы в проверках DTO", () => {
    expect(isVoiceClipSettingsDto(null)).toBe(false);
    expect(isVoiceClipSettingsDto("settings")).toBe(false);
    expect(isVoiceClipNotificationTestResponse(null)).toBe(false);
    expect(isVoiceClipNotificationTestResultDto("result")).toBe(false);
    expect(isVoiceClipTriggerResponse(null)).toBe(false);
    expect(isVoiceClipTriggerResponse("trigger")).toBe(false);
    expect(isVoiceClipHistoryEntryDto(null)).toBe(false);
  });

  it("требует новые поля уведомлений в настройках", () => {
    expect(isVoiceClipSettingsDto(settings)).toBe(true);
    expect(
      isVoiceClipSettingsDto({ ...settings, notifyTwitchChat: "true" })
    ).toBe(false);
    expect(
      isVoiceClipSettingsDto({ ...settings, notifyTelegram: undefined })
    ).toBe(false);
    expect(
      isVoiceClipSettingsDto({ ...settings, twitchNotificationTemplate: null })
    ).toBe(false);
    expect(
      isVoiceClipSettingsDto({ ...settings, telegramNotificationTemplate: 1 })
    ).toBe(false);
  });

  it("проверяет форму записи истории и ответа триггера", () => {
    expect(isVoiceClipHistoryEntryDto(entry)).toBe(true);
    expect(
      isVoiceClipHistoryEntryDto({ ...entry, twitchClipId: undefined })
    ).toBe(false);
    expect(isVoiceClipHistoryEntryDto({ ...entry, status: 1 })).toBe(false);
    expect(isVoiceClipHistoryEntryDto("<html>fallback</html>")).toBe(false);
    expect(isVoiceClipTriggerResponse(triggerResponse)).toBe(true);
    expect(isVoiceClipTriggerResponse({ entry })).toBe(false);
    expect(
      isVoiceClipTriggerResponse({
        entry,
        cooldownRemainingSeconds: Infinity,
      })
    ).toBe(false);
  });

  it("отклоняет HTML вместо JSON в trigger", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: "<!doctype html><html></html>" });

    await expect(
      api.trigger({ phrase: "привет мир", source: "auto" })
    ).rejects.toMatchObject({
      name: "VoiceClipsApiError",
      message: "Сервис вернул некорректный ответ на создание голосового клипа.",
    });
  });

  it("отклоняет trigger без entry", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: { cooldownRemainingSeconds: 60 } });

    await expect(
      api.trigger({ phrase: "привет мир", source: "manual" })
    ).rejects.toBeInstanceOf(VoiceClipsApiError);
  });

  it("отклоняет HTML и битую историю вместо массива записей", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValueOnce({ data: "<html>fallback</html>" });
    request.mockResolvedValueOnce({ data: [entry, { id: "broken" }] });
    request.mockResolvedValueOnce({ data: "not an array" });

    await expect(api.getHistory()).rejects.toMatchObject({
      name: "VoiceClipsApiError",
      message: "Сервис вернул некорректную историю голосовых клипов.",
    });
    await expect(api.getHistory()).rejects.toBeInstanceOf(VoiceClipsApiError);
    await expect(api.getHistory()).rejects.toBeInstanceOf(VoiceClipsApiError);
  });

  it("отклоняет некорректную запись истории по id", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValueOnce({ data: "<html>fallback</html>" });
    request.mockResolvedValueOnce({ data: { ...entry, id: null } });

    await expect(api.getHistoryEntry(entry.id)).rejects.toMatchObject({
      name: "VoiceClipsApiError",
      message: "Сервис вернул некорректную запись истории голосовых клипов.",
    });
    await expect(api.getHistoryEntry(entry.id)).rejects.toBeInstanceOf(
      VoiceClipsApiError
    );
  });

  it("использует запасное сообщение для неизвестной ошибки", async () => {
    const { api, request } = stubClient();

    request.mockRejectedValue("boom");

    const caught = await captureError(api.getSettings());

    expect(caught).toBeInstanceOf(VoiceClipsApiError);
    expect((caught as VoiceClipsApiError).message).toBe(
      "Не удалось выполнить запрос к сервису голосовых клипов."
    );
  });

  it("безопасно читает cooldownRemainingSeconds из не-объектного тела", () => {
    for (const body of [null, "error", 42, undefined]) {
      expect(
        new VoiceClipsApiError("x", 409, body).cooldownRemainingSeconds
      ).toBeUndefined();
    }
    expect(
      new VoiceClipsApiError("x", 409, { cooldownRemainingSeconds: -5 })
        .cooldownRemainingSeconds
    ).toBe(0);
    expect(
      new VoiceClipsApiError("x", 409, { cooldownRemainingSeconds: "10" })
        .cooldownRemainingSeconds
    ).toBeUndefined();
  });

  it("даёт запасное сообщение, если тело ошибки не объект или без текста", async () => {
    const { api, request } = stubClient();

    request.mockRejectedValueOnce({
      response: { status: 500, data: null },
    });
    const nullBody = await captureError(api.getSettings());
    expect((nullBody as VoiceClipsApiError).status).toBe(500);
    expect((nullBody as VoiceClipsApiError).message).toBe(
      "Сервис голосовых клипов ответил ошибкой HTTP 500."
    );

    request.mockRejectedValueOnce({
      response: { status: 502, data: { message: " ".repeat(3) } },
    });
    const emptyBody = await captureError(api.getSettings());
    expect((emptyBody as VoiceClipsApiError).message).toBe(
      "Сервис голосовых клипов ответил ошибкой HTTP 502."
    );
  });

  it("пробрасывает уже созданную VoiceClipsApiError без обёртки", async () => {
    const { api, request } = stubClient();
    const original = new VoiceClipsApiError("original", 400, {});
    request.mockRejectedValue(original);

    const caught = await captureError(api.getSettings());

    expect(caught).toBe(original);
  });
});
