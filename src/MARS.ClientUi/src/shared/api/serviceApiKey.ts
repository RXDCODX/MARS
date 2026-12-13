/**
 * Ключ доступа к сервисам приложения.
 *
 * Один владелец значения: страница и шапка не читают `localStorage` сами, а
 * спрашивают его здесь. Иначе три места разойдутся в имени ключа, в обрезке
 * пробелов и в обработке запрета хранилища, и «ключ есть» будет означать разное
 * на разных экранах.
 *
 * Заголовок — `X-Api-Key`: именно его читает `ServiceApiKeyAuthenticationHandler`
 * (`Api-Key` там же — альтернативное имя). Имя настраивается на сервере через
 * `ServiceAuth:ApiKeyHeaderName`, поэтому константа здесь — контракт по
 * умолчанию, а не единственный возможный вариант.
 */

import type { AxiosInstance, InternalAxiosRequestConfig } from "axios";

/** Ключ браузерного хранилища. Префикс отделяет его от пользовательских настроек. */
export const SERVICE_API_KEY_STORAGE_KEY = "mars:service-api-key";

/** Заголовок межсервисной аутентификации по умолчанию. */
export const SERVICE_API_KEY_HEADER = "X-Api-Key";

/** Флаг «Позже» живёт до конца сессии вкладки, а не навсегда. */
const SERVICE_API_KEY_PROMPT_SNOOZE_KEY = "mars:service-api-key-prompt-snoozed";

const SERVICE_API_KEY_CHANGED_EVENT = "mars:service-api-key-changed";
const SERVICE_API_KEY_REJECTED_EVENT = "mars:service-api-key-rejected";

/**
 * Маршруты, куда YARP Gateway сам подставляет ключ
 * (`ServiceApiKeyHeaderTransformProvider`).
 *
 * Клиентский ключ сюда отправлять нельзя: трансформация не заменяет заголовок,
 * а добавляет второй (`TryAddWithoutValidation`). Сервис получает `ключ, ключ`
 * одной строкой, сравнивает её целиком и отвечает 401.
 */
const GATEWAY_MANAGED_PATH_PREFIXES = [
  "/api/RootState",
  "/api/Dashboard",
  "/api/EnvironmentVariable",
  "/api/StreamArchive",
  "/api/ShikimoriRateLimiter",
] as const;

/**
 * Маршруты, где ключ ожидается от самого клиента
 * (`AuthorizationPolicy: ServiceApiKey` на маршруте Gateway).
 */
const CLIENT_KEY_PATH_PREFIXES = ["/api/Shikimori"] as const;

/** Событие отказа, которое слушает хост уведомлений. */
export interface ServiceApiKeyRejection {
  /** HTTP-статус ответа. */
  status: number;
  /** Путь запроса, на который ответил сервис. */
  path: string;
}

const isBrowser = (): boolean => typeof window !== "undefined";

/**
 * Путь запроса без origin.
 *
 * `HttpClient` передаёт в axios относительный путь (`/api/...`), но клиент
 * может получить и абсолютный URL — тогда `new URL` выделяет путь, а не
 * сравнивает строку с префиксом целиком.
 */
function pathOf(url: string): string {
  try {
    return new URL(url, "http://localhost").pathname;
  } catch {
    return url;
  }
}

function matchesPrefix(path: string, prefix: string): boolean {
  return path === prefix || path.startsWith(`${prefix}/`);
}

/** Маршрут закрыт на Gateway, ключ туда подставляет сам прокси. */
export function isGatewayManagedPath(path: string): boolean {
  const value = pathOf(path);

  return GATEWAY_MANAGED_PATH_PREFIXES.some(prefix =>
    matchesPrefix(value, prefix)
  );
}

/** Маршрут, которому ключ нужен от браузера. */
export function isClientKeyPath(path: string): boolean {
  const value = pathOf(path);

  return CLIENT_KEY_PATH_PREFIXES.some(prefix =>
    matchesPrefix(value, prefix)
  );
}

/**
 * Нужно ли вообще отправлять ключ на этот адрес.
 *
 * Только `/api/*`: хабы SignalR (`/hubs/*`) не принимают кастомные заголовки
 * из браузера, а статика и страницы ключа не требуют.
 */
export function shouldAttachServiceApiKey(url: string): boolean {
  const path = pathOf(url);

  if (!path.startsWith("/api/")) {
    return false;
  }

  return !isGatewayManagedPath(path);
}

/** Значение ключа без пробелов по краям; пустая строка — «не задан». */
export function normalizeServiceApiKey(
  value: string | null | undefined
): string {
  return value?.trim() ?? "";
}

/** Текущий ключ или `null`, если он не задан. */
export function getServiceApiKey(): string | null {
  if (!isBrowser()) {
    return null;
  }

  try {
    const value = normalizeServiceApiKey(
      window.localStorage.getItem(SERVICE_API_KEY_STORAGE_KEY)
    );

    return value || null;
  } catch {
    // Приватный режим и запрет сторонних данных: отсутствие доступа к
    // хранилищу — это «ключа нет», а не падение страницы.
    return null;
  }
}

/** Сохранить ключ. Пустое значение удаляет его. */
export function setServiceApiKey(value: string): void {
  if (!isBrowser()) {
    return;
  }

  const normalized = normalizeServiceApiKey(value);

  try {
    if (normalized) {
      window.localStorage.setItem(SERVICE_API_KEY_STORAGE_KEY, normalized);
    } else {
      window.localStorage.removeItem(SERVICE_API_KEY_STORAGE_KEY);
    }
  } catch {
    // Хранилище недоступно — сообщать об этом нечем, а форма уже закрывается.
    // Значение продолжит жить только до перезагрузки, поэтому подписчиков
    // уведомляем в любом случае.
  }

  emitChanged(normalized || null);
}

/** Удалить ключ. */
export function clearServiceApiKey(): void {
  setServiceApiKey("");
}

/** Пользователь отложил напоминание до конца сессии вкладки. */
export function snoozeServiceApiKeyPrompt(): void {
  if (!isBrowser()) {
    return;
  }

  try {
    window.sessionStorage.setItem(SERVICE_API_KEY_PROMPT_SNOOZE_KEY, "1");
  } catch {
    // Сессионное хранилище может быть закрыто; тогда напоминание просто
    // вернётся при следующем открытии главной.
  }
}

/** Напоминание уже отложено в этой сессии вкладки. */
export function isServiceApiKeyPromptSnoozed(): boolean {
  if (!isBrowser()) {
    return false;
  }

  try {
    return (
      window.sessionStorage.getItem(SERVICE_API_KEY_PROMPT_SNOOZE_KEY) === "1"
    );
  } catch {
    return false;
  }
}

function emitChanged(key: string | null): void {
  if (!isBrowser()) {
    return;
  }

  window.dispatchEvent(
    new CustomEvent<string | null>(SERVICE_API_KEY_CHANGED_EVENT, {
      detail: key,
    })
  );
}

/**
 * Подписка на изменение ключа: своя вкладка (событие модуля) и соседние
 * вкладки (`storage`). Возвращает функцию отписки.
 */
export function subscribeServiceApiKey(
  listener: (key: string | null) => void
): () => void {
  if (!isBrowser()) {
    return () => {};
  }

  const handleLocalChange = (event: Event) => {
    listener((event as CustomEvent<string | null>).detail ?? null);
  };

  const handleStorageChange = (event: StorageEvent) => {
    if (event.key !== SERVICE_API_KEY_STORAGE_KEY) {
      return;
    }

    listener(normalizeServiceApiKey(event.newValue) || null);
  };

  window.addEventListener(SERVICE_API_KEY_CHANGED_EVENT, handleLocalChange);
  window.addEventListener("storage", handleStorageChange);

  return () => {
    window.removeEventListener(
      SERVICE_API_KEY_CHANGED_EVENT,
      handleLocalChange
    );
    window.removeEventListener("storage", handleStorageChange);
  };
}

/**
 * Признак того, что отказ относится именно к сервисному ключу.
 *
 * Схема отвечает `WWW-Authenticate: ServiceApiKey` на 401. Для 403 заголовка
 * нет, поэтому сверяем путь с теми маршрутами, где ключ требует Gateway.
 * Остальные 401 в приложении (Twitch, Spotify, OAuth) ключа не касаются.
 */
export function isServiceApiKeyRejection(input: {
  status: number;
  url: string;
  wwwAuthenticate?: string | null;
}): boolean {
  if (input.status !== 401 && input.status !== 403) {
    return false;
  }

  if (input.wwwAuthenticate?.toLowerCase().includes("serviceapikey")) {
    return true;
  }

  return isClientKeyPath(input.url);
}

/** Сообщить подписчикам об отказе по ключу. */
export function notifyServiceApiKeyRejected(
  rejection: ServiceApiKeyRejection
): void {
  if (!isBrowser()) {
    return;
  }

  window.dispatchEvent(
    new CustomEvent<ServiceApiKeyRejection>(SERVICE_API_KEY_REJECTED_EVENT, {
      detail: rejection,
    })
  );
}

/** Подписка на отказы по ключу. Возвращает функцию отписки. */
export function onServiceApiKeyRejected(
  listener: (rejection: ServiceApiKeyRejection) => void
): () => void {
  if (!isBrowser()) {
    return () => {};
  }

  const handle = (event: Event) => {
    listener((event as CustomEvent<ServiceApiKeyRejection>).detail);
  };

  window.addEventListener(SERVICE_API_KEY_REJECTED_EVENT, handle);

  return () => {
    window.removeEventListener(SERVICE_API_KEY_REJECTED_EVENT, handle);
  };
}

function readHeader(headers: unknown, name: string): string | null {
  if (!headers || typeof headers !== "object") {
    return null;
  }

  const getter = (headers as { get?: (key: string) => unknown }).get;

  if (typeof getter === "function") {
    const value = getter.call(headers, name);

    return typeof value === "string" ? value : null;
  }

  const value = (headers as Record<string, unknown>)[name];

  return typeof value === "string" ? value : null;
}

/**
 * Проставить заголовок на конкретный запрос. Отдельная функция, чтобы правило
 * «кому нужен ключ» тестировалось без сети и без axios-адаптера.
 */
export function withServiceApiKeyHeader(
  config: InternalAxiosRequestConfig
): InternalAxiosRequestConfig {
  const key = getServiceApiKey();

  if (!key || !shouldAttachServiceApiKey(config.url ?? "")) {
    return config;
  }

  if (typeof config.headers?.set === "function") {
    config.headers.set(SERVICE_API_KEY_HEADER, key);
  } else {
    config.headers = {
      ...(config.headers ?? {}),
      [SERVICE_API_KEY_HEADER]: key,
    } as InternalAxiosRequestConfig["headers"];
  }

  return config;
}

/**
 * Подключить ключ к axios-инстансу сгенерированных клиентов.
 *
 * Вызывается из конструктора `HttpClient` — там же, где создан инстанс, — а не
 * на уровне приложения: инстансы создаются при импорте модулей, и глобальный
 * перехватчик мог бы подключиться позже первого запроса.
 */
export function installServiceApiKeyInterceptor(instance: AxiosInstance): void {
  instance.interceptors.request.use(withServiceApiKeyHeader);

  instance.interceptors.response.use(undefined, (error: unknown) => {
    const response = (
      error as { response?: { status?: number; headers?: unknown } }
    ).response;
    const config = (error as { config?: { url?: string } }).config;

    if (response?.status && config?.url) {
      const rejection = {
        status: response.status,
        url: config.url,
        wwwAuthenticate: readHeader(response.headers, "www-authenticate"),
      };

      // Только маршруты, куда ключ отправляет браузер: на закрытых Gateway
      // маршрутах клиентский ключ не поможет, и предлагать его было бы ложью.
      if (
        shouldAttachServiceApiKey(config.url) &&
        isServiceApiKeyRejection(rejection)
      ) {
        notifyServiceApiKeyRejected({
          status: response.status,
          path: pathOf(config.url),
        });
      }
    }

    return Promise.reject(error);
  });
}
