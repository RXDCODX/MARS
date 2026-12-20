import { describe, expect, it, vi } from "vitest";

import {
  type MediaCookieOperationResultDto,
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

    await expect(api.getStatus()).rejects.toThrow("Unauthorized");
  });

  it("отклоняет некорректный ответ и пробрасывает сетевую ошибку", async () => {
    const { api, request } = stubClient();

    request.mockResolvedValue({ data: { не: "конверт" } });
    await expect(api.getStatus()).rejects.toThrow("некорректный ответ");

    request.mockRejectedValue(new Error("Сеть недоступна"));
    await expect(api.getStatus()).rejects.toThrow("Сеть недоступна");
  });
});
