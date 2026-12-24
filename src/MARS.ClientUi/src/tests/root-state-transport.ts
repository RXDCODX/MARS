import axios from "axios";
import { type Mock, vi } from "vitest";

/**
 * Подмена транспорта сгенерированных клиентов.
 *
 * Имя осталось от прежнего RootState-транспорта, но перехватывает он
 * `/api/ConstantOverride`: `ConstantOverride` — обычный класс поверх
 * `HttpClient`, и его методы создаются в конструкторе. Поэтому подменять сам
 * класс бессмысленно: модуль уже загружен общим setup-файлом. Зато все клиенты
 * ходят в `axios.create(...).request`, и одна подмена экземпляра axios
 * перехватывает и чтение, и запись, не трогая настоящую сеть.
 */
interface FakeRequestConfig {
  method?: string;
  url?: string;
  data?: unknown;
}

interface FakeResponse {
  data: unknown;
}

export interface RootStateTransport {
  request: Mock<(config: FakeRequestConfig) => Promise<FakeResponse>>;
  /** Ответ на GET /api/ConstantOverride/:key: значение есть или записи нет. */
  setDetail(value: string | null): void;
  reset(): void;
  restore(): void;
}

const CREATE_RESPONSE: FakeResponse = { data: { success: true } };
const MISSING_RESPONSE: FakeResponse = { data: { success: false } };

const detailResponse = (value: string): FakeResponse => ({
  data: {
    success: true,
    data: { key: "theme", value, description: "" },
  },
});

export const installRootStateTransport = (): RootStateTransport => {
  const request = vi.fn<(config: FakeRequestConfig) => Promise<FakeResponse>>();
  // `HttpClient` подключает перехватчики сразу после `axios.create`, поэтому
  // двойник обязан их предоставить — иначе конструктор клиента падает ещё до
  // первого запроса, и подмена транспорта ломает тест вместо того, чтобы его
  // изолировать. Сами перехватчики в этом двойнике не выполняются: `request`
  // по-прежнему единственная точка выхода.
  const interceptorRegistry = { use: vi.fn() };
  const createSpy = vi.spyOn(axios, "create").mockReturnValue({
    request,
    defaults: { headers: {} },
    interceptors: {
      request: interceptorRegistry,
      response: interceptorRegistry,
    },
  } as never);

  const reset = () => {
    request.mockReset();
    request.mockImplementation(async config =>
      config.method === "POST" ? CREATE_RESPONSE : MISSING_RESPONSE
    );
  };

  reset();

  return {
    request,
    setDetail(value) {
      request.mockImplementation(async config => {
        if (config.method === "POST") {
          return CREATE_RESPONSE;
        }

        return value === null ? MISSING_RESPONSE : detailResponse(value);
      });
    },
    reset,
    restore() {
      createSpy.mockRestore();
    },
  };
};

/** Тело последнего POST-запроса сохранения темы (upsert), если он был. */
export const findRootStateWrite = (
  transport: RootStateTransport,
  key: string
): { key?: string; value?: string } | undefined => {
  let found: { key?: string; value?: string } | undefined;

  for (const [config] of transport.request.mock.calls) {
    if (config.method !== "POST") {
      continue;
    }

    const body = config.data as { key?: string; value?: string } | undefined;

    if (body?.key === key) {
      found = body;
    }
  }

  return found;
};
