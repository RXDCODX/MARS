import { describe, expect, it, vi } from "vitest";

import {
  isMediaCookiesAuthError,
  type MediaCookieOperationResultDto,
  MediaCookiesHttpError,
  YouTubeCookiesApi,
} from "./youtubeCookies";

const status = {
  providers: [],
  databaseAvailable: true,
  databaseMessage: undefined,
};

const operationResult: MediaCookieOperationResultDto = {
  succeeded: true,
  outcome: "saved",
  message: "Cookies проверены и сохранены.",
  status,
};

const stubClient = () => {
  const api = new YouTubeCookiesApi();
  const request = vi.fn();

  api.instance.request = request as never;

  return { api, request };
};

describe("YouTubeCookiesApi", () => {
  it("запрашивает статус GET /api/YouTube/cookies", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({
      data: { success: true, result: status, errorMessage: undefined },
    });

    const envelope = await api.getStatus();

    expect(envelope).toEqual({
      success: true,
      result: status,
      errorMessage: undefined,
    });
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/YouTube/cookies",
        method: "GET",
        headers: { Accept: "application/json" },
      })
    );
  });

  it("запрашивает состояние связки GET /api/YouTube/cookies/health с сигналом отмены", async () => {
    const { api, request } = stubClient();
    const health = {
      providers: [],
      databaseAvailable: true,
      databaseMessage: undefined,
    };
    const controller = new AbortController();

    request.mockResolvedValue({
      data: { success: true, result: health, errorMessage: undefined },
    });

    const envelope = await api.getHealth({ signal: controller.signal });

    expect(envelope).toEqual({
      success: true,
      result: health,
      errorMessage: undefined,
    });
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/YouTube/cookies/health",
        method: "GET",
        signal: controller.signal,
        headers: { Accept: "application/json" },
      })
    );
  });

  it("загружает файл как multipart-поле file для нужного провайдера", async () => {
    const { api, request } = stubClient();
    const file = new File(["# Netscape HTTP Cookie File"], "cookies.txt", {
      type: "text/plain",
    });

    request.mockResolvedValue({
      data: { success: true, result: operationResult, errorMessage: undefined },
    });

    const envelope = await api.upload("yandex-music", file);

    expect(envelope.result).toEqual(operationResult);

    const config = request.mock.calls[0][0] as {
      url: string;
      method: string;
      data: FormData;
      headers?: Record<string, string>;
    };

    expect(config.url).toBe("/api/YouTube/cookies/yandex-music");
    expect(config.method).toBe("PUT");
    expect(config.data).toBeInstanceOf(FormData);
    expect(config.data.get("file")).toBe(file);
    expect(config.headers?.["Content-Type"]).toBeUndefined();
  });

  it("удаляет cookies через DELETE и перепроверяет через POST /verify", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({
      data: { success: true, result: operationResult, errorMessage: undefined },
    });

    await api.remove("youtube");
    await api.verify("youtube");

    expect(request.mock.calls[0][0]).toMatchObject({
      url: "/api/YouTube/cookies/youtube",
      method: "DELETE",
    });
    expect(request.mock.calls[1][0]).toMatchObject({
      url: "/api/YouTube/cookies/youtube/verify",
      method: "POST",
    });
  });

  it("запрашивает синхронизацию и проверку userscript через POST", async () => {
    const { api, request } = stubClient();
    const controller = new AbortController();

    request.mockResolvedValue({
      data: { success: true, errorMessage: undefined },
    });

    const syncEnvelope = await api.requestUserscriptSync("youtube", {
      signal: controller.signal,
    });
    const pingEnvelope = await api.pingUserscript("yandex-music");

    expect(syncEnvelope).toEqual({
      success: true,
      errorMessage: undefined,
    });
    expect(pingEnvelope.success).toBe(true);
    expect(request.mock.calls[0][0]).toMatchObject({
      url: "/api/YouTube/cookies/youtube/userscript/sync-request",
      method: "POST",
      signal: controller.signal,
      headers: { Accept: "application/json" },
    });
    expect(request.mock.calls[1][0]).toMatchObject({
      url: "/api/YouTube/cookies/yandex-music/userscript/ping",
      method: "POST",
      headers: { Accept: "application/json" },
    });
  });

  it("сохраняет result бизнес-отказа при HTTP 200 и success: false", async () => {
    const { api, request } = stubClient();
    const rejected = {
      succeeded: false,
      outcome: "rejected",
      message: "Проверка cookies отклонена.",
      status,
    };

    request.mockResolvedValue({
      data: {
        success: false,
        result: rejected,
        errorMessage: rejected.message,
        statusCode: 400,
      },
    });

    const envelope = await api.upload(
      "youtube",
      new File(["x"], "cookies.txt", { type: "text/plain" })
    );

    expect(envelope.success).toBe(false);
    expect(envelope.result).toEqual(rejected);
  });

  it("доносит detail и title ошибки problem+json", async () => {
    const { api, request } = stubClient();

    request.mockRejectedValue({
      response: {
        status: 400,
        data: {
          title: "Invalid cookie provider",
          detail: "Unknown cookie provider 'twitch'.",
        },
      },
    });

    await expect(api.remove("youtube")).rejects.toThrow(
      "Unknown cookie provider 'twitch'."
    );

    request.mockRejectedValue({
      response: {
        status: 401,
        data: { title: "Unauthorized" },
      },
    });

    const captureError = async (promise: Promise<unknown>) => {
      try {
        await promise;
      } catch (error) {
        return error;
      }

      throw new Error("Ожидалась ошибка API.");
    };

    const unauthorized = await captureError(api.getStatus());

    expect(unauthorized).toBeInstanceOf(MediaCookiesHttpError);
    expect((unauthorized as MediaCookiesHttpError).status).toBe(401);
    expect((unauthorized as MediaCookiesHttpError).message).toContain(
      "Сервис требует ключ доступа"
    );
    expect((unauthorized as MediaCookiesHttpError).message).toContain(
      "X-Api-Key"
    );
    expect(isMediaCookiesAuthError(unauthorized)).toBe(true);

    request.mockRejectedValue({
      response: {
        status: 403,
        data: { title: "Forbidden" },
      },
    });

    const forbidden = await captureError(api.getStatus());

    expect(isMediaCookiesAuthError(forbidden)).toBe(true);
    expect((forbidden as MediaCookiesHttpError).message).toContain(
      "Сервис отклонил ключ доступа"
    );

    request.mockRejectedValue({
      response: {
        status: 500,
        data: { detail: "Сервис временно недоступен." },
      },
    });

    const serverError = await captureError(api.getStatus());

    expect(isMediaCookiesAuthError(serverError)).toBe(false);
    expect((serverError as Error).message).toBe("Сервис временно недоступен.");
  });

  it("отклоняет некорректный ответ и пробрасывает сетевую ошибку", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: { не: "конверт" } });
    await expect(api.getStatus()).rejects.toThrow("некорректный ответ");

    request.mockRejectedValue(new Error("Сеть недоступна"));
    await expect(api.getStatus()).rejects.toThrow("Сеть недоступна");
  });

  it("сохраняет result бизнес-отказа нового конверта userscript", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({
      data: {
        success: false,
        result: undefined,
        errorMessage: "Синтаксическая ошибка в теле userscript.",
        statusCode: 400,
      },
    });

    const envelope = await api.saveUserscript("const x = ;");

    expect(envelope.success).toBe(false);
    expect(envelope.errorMessage).toBe(
      "Синтаксическая ошибка в теле userscript."
    );
  });

  it("запрашивает и сохраняет тело userscript, сбрасывает к встроенному", async () => {
    const { api, request } = stubClient();
    const documentDto = {
      revision: 3,
      content: "return 1;",
      isBuiltin: false,
      isPinned: true,
      updatedAtUtc: "2026-12-20T12:00:00Z",
      sizeBytes: 9,
    };

    request.mockResolvedValue({
      data: { success: true, result: documentDto, errorMessage: undefined },
    });

    const loaded = await api.getUserscript();

    expect(loaded.result).toEqual(documentDto);
    expect(request.mock.calls[0][0]).toMatchObject({
      url: "/api/YouTube/cookies/userscript",
      method: "GET",
      headers: { Accept: "application/json" },
    });

    await api.saveUserscript("return 2;");

    expect(request.mock.calls[1][0]).toMatchObject({
      url: "/api/YouTube/cookies/userscript",
      method: "PUT",
      data: { content: "return 2;" },
      headers: { Accept: "application/json" },
    });

    await api.resetUserscript();

    expect(request.mock.calls[2][0]).toMatchObject({
      url: "/api/YouTube/cookies/userscript/reset",
      method: "POST",
      headers: { Accept: "application/json" },
    });
    expect(request.mock.calls[2][0].data).toBeUndefined();
  });

  it("работает с историей ревизий: список, чтение, восстановление, закрепление", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({
      data: {
        success: true,
        result: [
          {
            revision: 3,
            isPinned: true,
            isActive: true,
            sizeBytes: 9,
            createdAtUtc: "2026-12-20T12:00:00Z",
          },
        ],
        errorMessage: undefined,
      },
    });

    await api.getUserscriptRevisions();
    await api.getUserscriptRevision(3);
    await api.restoreUserscriptRevision(3);
    await api.setUserscriptRevisionPinned(3, true);
    await api.setUserscriptRevisionPinned(3, false);

    expect(request.mock.calls.map(call => call[0])).toEqual([
      expect.objectContaining({
        url: "/api/YouTube/cookies/userscript/revisions",
        method: "GET",
      }),
      expect.objectContaining({
        url: "/api/YouTube/cookies/userscript/revisions/3",
        method: "GET",
      }),
      expect.objectContaining({
        url: "/api/YouTube/cookies/userscript/revisions/3/restore",
        method: "POST",
      }),
      expect.objectContaining({
        url: "/api/YouTube/cookies/userscript/revisions/3/pin",
        method: "PUT",
        data: { pinned: true },
      }),
      expect.objectContaining({
        url: "/api/YouTube/cookies/userscript/revisions/3/pin",
        method: "PUT",
        data: { pinned: false },
      }),
    ]);
  });

  it("передаёт фильтры и лимит логов cookies", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({
      data: { success: true, result: [], errorMessage: undefined },
    });

    await api.getLogs();
    await api.getLogs({
      provider: "youtube",
      source: "userscript",
      limit: 50,
      signal: undefined,
    });

    expect(request.mock.calls[0][0]).toMatchObject({
      url: "/api/YouTube/cookies/logs",
      method: "GET",
      params: { provider: undefined, source: undefined, limit: 200 },
    });
    expect(request.mock.calls[1][0]).toMatchObject({
      url: "/api/YouTube/cookies/logs",
      method: "GET",
      params: { provider: "youtube", source: "userscript", limit: 50 },
    });
  });

  it("скачивает текст загрузчика как plain text и проверяет ответ", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: "// ==UserScript==\n" });

    const text = await api.getUserscriptLoader();

    expect(text).toBe("// ==UserScript==\n");
    expect(request).toHaveBeenCalledWith(
      expect.objectContaining({
        url: "/api/YouTube/cookies/userscript.user.js",
        method: "GET",
        responseType: "text",
        headers: { Accept: "text/javascript, text/plain, */*" },
      })
    );

    const config = request.mock.calls[0][0] as {
      transformResponse: ((value: string) => string)[];
    };
    expect(config.transformResponse[0]("{raw}")).toBe("{raw}");

    request.mockResolvedValue({ data: " ".repeat(3) });
    await expect(api.getUserscriptLoader()).rejects.toThrow(
      "Сервис вернул пустой userscript."
    );

    request.mockRejectedValue({
      response: { status: 404, data: { detail: "Loader missing" } },
    });
    await expect(api.getUserscriptLoader()).rejects.toThrow("Loader missing");
  });
});
