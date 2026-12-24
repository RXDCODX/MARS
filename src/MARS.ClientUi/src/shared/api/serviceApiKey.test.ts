import type { AxiosInstance, InternalAxiosRequestConfig } from "axios";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  clearServiceApiKey,
  getServiceApiKey,
  installServiceApiKeyInterceptor,
  isClientKeyPath,
  isGatewayManagedPath,
  isServiceApiKeyPromptSnoozed,
  isServiceApiKeyRejection,
  normalizeServiceApiKey,
  onServiceApiKeyRejected,
  SERVICE_API_KEY_HEADER,
  SERVICE_API_KEY_STORAGE_KEY,
  setServiceApiKey,
  shouldAttachServiceApiKey,
  snoozeServiceApiKeyPrompt,
  subscribeServiceApiKey,
  withServiceApiKeyHeader,
} from "./serviceApiKey";

describe("serviceApiKey", () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("stores a trimmed key and reads it back", () => {
    setServiceApiKey("  secret-key  ");

    expect(localStorage.getItem(SERVICE_API_KEY_STORAGE_KEY)).toBe(
      "secret-key"
    );
    expect(getServiceApiKey()).toBe("secret-key");
  });

  it("returns null for a missing or blank key", () => {
    expect(getServiceApiKey()).toBeNull();

    setServiceApiKey(" ".repeat(3));

    expect(getServiceApiKey()).toBeNull();
    expect(localStorage.getItem(SERVICE_API_KEY_STORAGE_KEY)).toBeNull();
  });

  it("removes the key on clear", () => {
    setServiceApiKey("secret");
    clearServiceApiKey();

    expect(getServiceApiKey()).toBeNull();
  });

  it("notifies local subscribers on change", () => {
    const listener = vi.fn();
    const unsubscribe = subscribeServiceApiKey(listener);

    setServiceApiKey("secret");
    clearServiceApiKey();
    unsubscribe();
    setServiceApiKey("ignored");

    expect(listener.mock.calls).toEqual([["secret"], [null]]);
  });

  it("remembers a snoozed prompt for the session only", () => {
    expect(isServiceApiKeyPromptSnoozed()).toBe(false);

    snoozeServiceApiKeyPrompt();

    expect(isServiceApiKeyPromptSnoozed()).toBe(true);
    expect(
      localStorage.getItem("mars:service-api-key-prompt-snoozed")
    ).toBeNull();
  });

  it("normalizes null and whitespace to an empty string", () => {
    expect(normalizeServiceApiKey(null)).toBe("");
    expect(normalizeServiceApiKey(undefined)).toBe("");
    expect(normalizeServiceApiKey("  a  ")).toBe("a");
  });

  describe("shouldAttachServiceApiKey", () => {
    it("attaches to regular service routes", () => {
      expect(shouldAttachServiceApiKey("/api/WaifuRoll/waifus")).toBe(true);
      expect(shouldAttachServiceApiKey("/api/Shikimori/anime")).toBe(true);
      expect(shouldAttachServiceApiKey("/api/YouTube/cookies")).toBe(true);
      expect(
        shouldAttachServiceApiKey("/api/YouTube/cookies/youtube/verify")
      ).toBe(true);
    });

    it("treats media cookies routes as client-key paths", () => {
      expect(isClientKeyPath("/api/YouTube/cookies")).toBe(true);
      expect(isClientKeyPath("/api/YouTube/cookies/youtube")).toBe(true);
      expect(isClientKeyPath("/api/YouTube/cookies/yandex-music/verify")).toBe(
        true
      );
      expect(isClientKeyPath("https://example.test/api/YouTube/cookies")).toBe(
        true
      );
      expect(isClientKeyPath("/api/YouTube/other")).toBe(false);
      expect(isGatewayManagedPath("/api/YouTube/cookies")).toBe(false);
    });

    it("skips routes where Gateway injects the key itself", () => {
      expect(
        shouldAttachServiceApiKey("/api/ConstantOverride/SOUND_REQUEST_LAYOUT")
      ).toBe(false);
      expect(shouldAttachServiceApiKey("/api/Dashboard/overview")).toBe(false);
      expect(shouldAttachServiceApiKey("/api/EnvironmentVariable/all")).toBe(
        false
      );
      expect(shouldAttachServiceApiKey("/api/ConstantOverride/catalog")).toBe(
        false
      );
      expect(shouldAttachServiceApiKey("/api/StreamArchive/items")).toBe(false);
      expect(
        shouldAttachServiceApiKey("/api/ShikimoriRateLimiter/status")
      ).toBe(false);
      expect(shouldAttachServiceApiKey("/api/Steam/account")).toBe(false);
      expect(shouldAttachServiceApiKey("/api/Tekken/status")).toBe(false);
      expect(shouldAttachServiceApiKey("/api/Framedata/characters")).toBe(
        false
      );
    });

    it("skips non-API traffic such as hubs and static files", () => {
      expect(shouldAttachServiceApiKey("/hubs/overlay")).toBe(false);
      expect(shouldAttachServiceApiKey("/assets/logo.svg")).toBe(false);
    });

    it("resolves absolute URLs to their path", () => {
      expect(
        shouldAttachServiceApiKey("https://example.test/api/Shikimori/anime")
      ).toBe(true);
      expect(
        shouldAttachServiceApiKey(
          "https://example.test/api/ConstantOverride/SOUND_REQUEST_LAYOUT"
        )
      ).toBe(false);
    });
  });

  describe("isServiceApiKeyRejection", () => {
    it("recognizes the authentication scheme header", () => {
      expect(
        isServiceApiKeyRejection({
          status: 401,
          url: "/api/WaifuRoll/waifus",
          wwwAuthenticate: "ServiceApiKey",
        })
      ).toBe(true);
    });

    it("recognizes a rejected client-key route without the header", () => {
      expect(
        isServiceApiKeyRejection({
          status: 403,
          url: "/api/Shikimori/anime",
        })
      ).toBe(true);
      expect(
        isServiceApiKeyRejection({
          status: 403,
          url: "/api/YouTube/cookies",
        })
      ).toBe(true);
    });

    it("ignores unrelated failures", () => {
      expect(
        isServiceApiKeyRejection({
          status: 401,
          url: "/api/Twitch/auth",
        })
      ).toBe(false);
      expect(
        isServiceApiKeyRejection({
          status: 500,
          url: "/api/Shikimori/anime",
        })
      ).toBe(false);
    });
  });

  describe("axios interceptor", () => {
    /**
     * Минимальный двойник axios-инстанса: хранит обработчики, которые
     * регистрирует `installServiceApiKeyInterceptor`, и прогоняет через них
     * конфиг запроса. Сеть и настоящий axios тесту не нужны.
     */
    const createInstance = () => {
      const handlers: {
        request?: (
          config: InternalAxiosRequestConfig
        ) => InternalAxiosRequestConfig | Promise<InternalAxiosRequestConfig>;
        responseError?: (error: unknown) => Promise<never>;
      } = {};

      const instance = {
        interceptors: {
          request: {
            use: (
              handler: (
                config: InternalAxiosRequestConfig
              ) =>
                | InternalAxiosRequestConfig
                | Promise<InternalAxiosRequestConfig>
            ) => {
              handlers.request = handler;
            },
          },
          response: {
            use: (
              _onFulfilled: unknown,
              onRejected: (error: unknown) => Promise<never>
            ) => {
              handlers.responseError = onRejected;
            },
          },
        },
      } as unknown as AxiosInstance;

      installServiceApiKeyInterceptor(instance);

      const run = async (url: string) => {
        const headers = new Map<string, string>();

        const config = {
          url,
          headers: {
            set: (name: string, value: string) => headers.set(name, value),
            get: (name: string) => headers.get(name),
          },
        } as unknown as InternalAxiosRequestConfig;

        await handlers.request?.(config);

        return headers;
      };

      const reject = async (error: unknown) => {
        await handlers.responseError?.(error);
      };

      return { run, reject };
    };

    it("adds the header to protected requests", async () => {
      setServiceApiKey("secret");

      const headers = await createInstance().run("/api/Shikimori/anime");

      expect(headers.get(SERVICE_API_KEY_HEADER)).toBe("secret");
    });

    it("adds the header to media cookies routes", async () => {
      setServiceApiKey("secret");

      const headers = await createInstance().run("/api/YouTube/cookies");

      expect(headers.get(SERVICE_API_KEY_HEADER)).toBe("secret");
    });

    it("does not add the header to gateway-managed routes", async () => {
      setServiceApiKey("secret");

      const headers = await createInstance().run(
        "/api/ConstantOverride/SOUND_REQUEST_LAYOUT"
      );

      expect(headers.has(SERVICE_API_KEY_HEADER)).toBe(false);
    });

    it("does nothing when no key is stored", async () => {
      const headers = await createInstance().run("/api/WaifuRoll/waifus");

      expect(headers.has(SERVICE_API_KEY_HEADER)).toBe(false);
    });

    it("reports a ServiceApiKey rejection for media cookies routes", async () => {
      const listener = vi.fn();
      const unsubscribe = onServiceApiKeyRejected(listener);
      const { reject } = createInstance();

      await (async () => {
        try {
          await reject({
            config: { url: "/api/YouTube/cookies/youtube" },
            response: {
              status: 401,
              headers: {},
            },
          });
        } catch {
          // Перехватчик пробрасывает ошибку дальше — здесь она не нужна.
        }
      })();

      unsubscribe();

      expect(listener).toHaveBeenCalledWith({
        status: 401,
        path: "/api/YouTube/cookies/youtube",
      });
    });

    it("reports a ServiceApiKey rejection to subscribers", async () => {
      const listener = vi.fn();
      const unsubscribe = onServiceApiKeyRejected(listener);
      const { reject } = createInstance();

      await (async () => {
        try {
          await reject({
            config: { url: "/api/Shikimori/anime" },
            response: {
              status: 401,
              headers: { "www-authenticate": "ServiceApiKey" },
            },
          });
        } catch {
          // Перехватчик пробрасывает ошибку дальше — здесь она не нужна.
        }
      })();

      unsubscribe();

      expect(listener).toHaveBeenCalledWith({
        status: 401,
        path: "/api/Shikimori/anime",
      });
    });

    it("ignores rejections on gateway-managed routes", async () => {
      const listener = vi.fn();
      const unsubscribe = onServiceApiKeyRejected(listener);
      const { reject } = createInstance();

      await (async () => {
        try {
          await reject({
            config: { url: "/api/ConstantOverride/SOUND_REQUEST_LAYOUT" },
            response: {
              status: 401,
              headers: { "www-authenticate": "ServiceApiKey" },
            },
          });
        } catch {
          // См. предыдущий тест: отказ по-прежнему пробрасывается.
        }
      })();

      unsubscribe();

      expect(listener).not.toHaveBeenCalled();
    });

    it("withServiceApiKeyHeader без headers.set ничего не меняет", () => {
      setServiceApiKey("secret");

      const plain = {
        url: "/api/Shikimori/anime",
        headers: {},
      } as unknown as InternalAxiosRequestConfig;
      expect(withServiceApiKeyHeader(plain).headers).toEqual({});

      const noHeaders = {
        url: "/api/Shikimori/anime",
      } as unknown as InternalAxiosRequestConfig;
      expect(withServiceApiKeyHeader(noHeaders)).toBe(noHeaders);

      const noUrl = {} as unknown as InternalAxiosRequestConfig;
      expect(withServiceApiKeyHeader(noUrl)).toBe(noUrl);
    });

    it("ответная ошибка без response/config просто пробрасывается", async () => {
      const listener = vi.fn();
      const unsubscribe = onServiceApiKeyRejected(listener);
      const { reject } = createInstance();
      const error = new Error("network");

      await expect(reject(error)).rejects.toBe(error);
      await expect(reject({ response: { status: 500 } })).rejects.toBeTruthy();

      unsubscribe();
      expect(listener).not.toHaveBeenCalled();
    });

    it("читает www-authenticate через headers.get", async () => {
      const listener = vi.fn();
      const unsubscribe = onServiceApiKeyRejected(listener);
      const { reject } = createInstance();

      try {
        await reject({
          config: { url: "/api/Shikimori/anime" },
          response: {
            status: 401,
            headers: {
              get: (name: string) =>
                name === "www-authenticate" ? "ServiceApiKey" : null,
            },
          },
        });
      } catch {
        // проброс ожидаем
      }
      unsubscribe();
      expect(listener).toHaveBeenCalledWith({
        status: 401,
        path: "/api/Shikimori/anime",
      });
    });

    it("isGatewayManagedPath/isClientKeyPath по префиксам и абсолютным URL", () => {
      expect(isGatewayManagedPath("/api/Steam")).toBe(true);
      expect(isGatewayManagedPath("/api/Steam/account")).toBe(true);
      expect(isGatewayManagedPath("/api/SteamX")).toBe(false);
      expect(isGatewayManagedPath("/api/ConstantOverride")).toBe(true);
      expect(isGatewayManagedPath("/api/ConstantOverrideX")).toBe(false);
      expect(isClientKeyPath("/api/Shikimori/anime")).toBe(true);
      expect(isClientKeyPath("https://example.com/api/Shikimori")).toBe(true);
      expect(isClientKeyPath("/api/WaifuRoll")).toBe(false);
    });
  });

  it("storage event и unsubscribe для subscribeServiceApiKey", () => {
    const listener = vi.fn();
    const unsubscribe = subscribeServiceApiKey(listener);
    window.dispatchEvent(
      new StorageEvent("storage", {
        key: SERVICE_API_KEY_STORAGE_KEY,
        newValue: "  other-tab-key  ",
      })
    );
    window.dispatchEvent(
      new StorageEvent("storage", { key: "unrelated", newValue: "x" })
    );
    unsubscribe();
    window.dispatchEvent(
      new StorageEvent("storage", {
        key: SERVICE_API_KEY_STORAGE_KEY,
        newValue: "after",
      })
    );
    expect(listener).toHaveBeenCalledWith("other-tab-key");
    expect(listener).toHaveBeenCalledTimes(1);
  });

  it("!isBrowser ветки: subscribe/onRejected возвращают no-op unsubscribe", () => {
    const original = globalThis.localStorage;
    Object.defineProperty(globalThis, "localStorage", {
      configurable: true,
      value: undefined,
    });
    try {
      const listener = vi.fn();
      const unsub1 = subscribeServiceApiKey(listener);
      const unsub2 = onServiceApiKeyRejected(listener);
      expect(() => {
        unsub1();
        unsub2();
      }).not.toThrow();
      expect(listener).not.toHaveBeenCalled();
      expect(getServiceApiKey()).toBeNull();
      expect(() => setServiceApiKey("x")).not.toThrow();
      expect(isServiceApiKeyPromptSnoozed()).toBe(false);
      expect(() => snoozeServiceApiKeyPrompt()).not.toThrow();
    } finally {
      Object.defineProperty(globalThis, "localStorage", {
        configurable: true,
        value: original,
      });
    }
  });
});
