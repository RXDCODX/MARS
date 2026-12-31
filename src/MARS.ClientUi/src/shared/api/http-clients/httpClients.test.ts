import { describe, expect, it, vi } from "vitest";

import {
  DiscordLinkRulesApi,
  LinkRulesApi,
  TelegramLinkRulesApi,
} from "../manual";
import { AutoMessages } from "./AutoMessages";
import { ChannelRewardsManager } from "./ChannelRewardsManager";
import { Commands } from "./Commands";
import { Dashboard } from "./Dashboard";
import { Discord } from "./Discord";
import { DownloadJobs } from "./DownloadJobs";
import { Emotes } from "./Emotes";
import { EnvironmentVariable } from "./EnvironmentVariable";
import { Framedata } from "./Framedata";
import { GooglePhotos } from "./GooglePhotos";
import { HelloVideos } from "./HelloVideos";
import {
  ContentType,
  HttpClient,
  parseResponseBody,
  unwrapOperationResult,
} from "./http-client";
import { Leaderboard } from "./Leaderboard";
import { LinkRules } from "./LinkRules";
import { LoggerTest } from "./LoggerTest";
import { MediaAlerts } from "./MediaAlerts";
import { MediaDownloadArtifacts } from "./MediaDownloadArtifacts";
import { MediaInfoApi } from "./MediaInfoApi";
import { MediaStorage } from "./MediaStorage";
import { Memory } from "./Memory";
import { Obs } from "./Obs";
import { OverlayTestEvent } from "./OverlayTestEvent";
import { RandomMeme } from "./RandomMeme";
import { RootState } from "./RootState";
import { RxdcodxViewers } from "./RxdcodxViewers";
import { Scoreboard } from "./Scoreboard";
import { ServerStats } from "./ServerStats";
import { Shikimori } from "./Shikimori";
import { ShikimoriRateLimiter } from "./ShikimoriRateLimiter";
import { SoundRequest } from "./SoundRequest";
import { StreamArchive } from "./StreamArchive";
import { Telegram } from "./Telegram";
import { TelegramAlert } from "./TelegramAlert";
import { TelegramClipboardCopy } from "./TelegramClipboardCopy";
import { TestLogger } from "./TestLogger";
import { TtsAudio } from "./TtsAudio";
import { TwitchAuth } from "./TwitchAuth";
import { TwitchConsole } from "./TwitchConsole";
import { TwitchPredictions } from "./TwitchPredictions";
import { TwitchRewards } from "./TwitchRewards";
import { TwitchUsers } from "./TwitchUsers";
import { VoiceClips } from "./VoiceClips";
import { WaifuRoll } from "./WaifuRoll";
import { WaifuRollCatalog } from "./WaifuRollCatalog";
import { WaifuRollImage } from "./WaifuRollImage";
import { WTelegram } from "./WTelegram";
import { YouTubeCache } from "./YouTubeCache";

/**
 * Сгенерированные клиенты: ни один метод не должен падать до `request` и обязан
 * делегировать ему ровно один вызов с path/method. Аргументы подбираются по
 * длине функции: первые кандидаты — пустые объекты/строки, дальше смешанные
 * формы (`"id"`, `{}`) для сигнатур вида `(id, data, params)`.
 */
type ClientCtor = new (
  config?: Record<string, unknown>
) => Record<string, unknown>;

const clients: Array<[string, ClientCtor]> = [
  ["AutoMessages", AutoMessages],
  ["ChannelRewardsManager", ChannelRewardsManager],
  ["Commands", Commands],
  ["Dashboard", Dashboard],
  ["Discord", Discord],
  ["DownloadJobs", DownloadJobs],
  ["Emotes", Emotes],
  ["EnvironmentVariable", EnvironmentVariable],
  ["Framedata", Framedata],
  ["GooglePhotos", GooglePhotos],
  ["HelloVideos", HelloVideos],
  ["Leaderboard", Leaderboard],
  ["LinkRules", LinkRules],
  ["LoggerTest", LoggerTest],
  ["MediaAlerts", MediaAlerts],
  ["MediaDownloadArtifacts", MediaDownloadArtifacts],
  ["MediaInfoApi", MediaInfoApi],
  ["MediaStorage", MediaStorage],
  ["Memory", Memory],
  ["Obs", Obs],
  ["OverlayTestEvent", OverlayTestEvent],
  ["RandomMeme", RandomMeme],
  ["RootState", RootState],
  ["RxdcodxViewers", RxdcodxViewers],
  ["Scoreboard", Scoreboard],
  ["ServerStats", ServerStats],
  ["Shikimori", Shikimori],
  ["ShikimoriRateLimiter", ShikimoriRateLimiter],
  ["SoundRequest", SoundRequest],
  ["StreamArchive", StreamArchive],
  ["Telegram", Telegram],
  ["TelegramAlert", TelegramAlert],
  ["TelegramClipboardCopy", TelegramClipboardCopy],
  ["TestLogger", TestLogger],
  ["TtsAudio", TtsAudio],
  ["TwitchAuth", TwitchAuth],
  ["TwitchConsole", TwitchConsole],
  ["TwitchPredictions", TwitchPredictions],
  ["TwitchRewards", TwitchRewards],
  ["TwitchUsers", TwitchUsers],
  ["VoiceClips", VoiceClips],
  ["WaifuRoll", WaifuRoll],
  ["WaifuRollCatalog", WaifuRollCatalog],
  ["WaifuRollImage", WaifuRollImage],
  ["WTelegram", WTelegram],
  ["YouTubeCache", YouTubeCache],
  ["LinkRulesApi (manual)", LinkRulesApi],
  ["TelegramLinkRulesApi (manual)", TelegramLinkRulesApi],
  ["DiscordLinkRulesApi (manual)", DiscordLinkRulesApi],
] as unknown as Array<[string, ClientCtor]>;

const EXCLUDED = new Set([
  "request",
  "setSecurityData",
  "instance",
  "securityData",
  "securityWorker",
  "secure",
  "format",
]);

function argCandidates(length: number): unknown[][] {
  const fill = (n: number, make: (i: number) => unknown) =>
    Array.from({ length: n }, (_, i) => make(i));

  const sets: unknown[][] = [
    fill(length, () => ({})),
    fill(length, () => "id-1"),
    fill(length, i => (i === 0 ? "id-1" : {})),
    fill(length, i => (i === 0 ? {} : "id-1")),
    fill(length + 1, i => (i === 0 ? "id-1" : {})),
    fill(length + 1, () => ({})),
    [{}],
    ["id-1", {}],
    [],
  ];

  const seen = new Set<string>();

  return sets.filter(args => {
    const key = JSON.stringify(args);

    if (seen.has(key)) {
      return false;
    }
    seen.add(key);

    return true;
  });
}

async function callMethod(
  instance: Record<string, unknown>,
  name: string
): Promise<{ stub: ReturnType<typeof vi.fn>; result: unknown }> {
  const fn = instance[name] as (...args: unknown[]) => unknown;
  const stub = vi.fn(async () => ({
    data: { success: true, data: [] as unknown[] },
  }));

  instance.request = stub;

  let lastError: unknown = null;

  for (const args of argCandidates(fn.length)) {
    stub.mockClear();

    try {
      const result = await fn(...args);

      if (stub.mock.calls.length > 0) {
        return { stub, result };
      }
    } catch (error) {
      lastError = error;
    }
  }

  throw lastError instanceof Error
    ? lastError
    : new Error(`метод ${name} не достиг request`);
}

describe("сгенерированные и ручные API-клиенты", () => {
  for (const [clientName, Ctor] of clients) {
    describe(clientName, () => {
      const probe = new Ctor({}) as Record<string, unknown>;
      const methodNames = Object.entries(probe)
        .filter(
          ([name, value]) => typeof value === "function" && !EXCLUDED.has(name)
        )
        .map(([name]) => name);

      it("имеет методы для проверки", () => {
        expect(methodNames.length).toBeGreaterThan(0);
      });

      for (const methodName of methodNames) {
        it(`${methodName} делегирует в request`, async () => {
          const instance = new Ctor({}) as Record<string, unknown>;
          const { stub, result } = await callMethod(instance, methodName);

          expect(stub).toHaveBeenCalledTimes(1);

          const arg = stub.mock.calls[0][0] as {
            path: string;
            method: string;
          };

          expect(arg.path).toEqual(expect.any(String));
          expect(arg.path.startsWith("/")).toBe(true);
          expect(arg.method).toEqual(expect.any(String));
          expect(result).toEqual({ data: { success: true, data: [] } });
        });
      }
    });
  }
});

describe("MediaAlerts (контракт generated-клиента)", () => {
  it("alertsMediaAlertsCreate отправляет POST /api/Alerts/media-alerts", async () => {
    const client = new MediaAlerts();
    const stub = vi.fn(async () => ({ data: { success: true } }));

    client.request = stub as never;

    const body = { id: "media-1" } as never;

    await client.alertsMediaAlertsCreate(body);

    expect(stub).toHaveBeenCalledTimes(1);
    expect(stub).toHaveBeenCalledWith(
      expect.objectContaining({
        path: "/api/Alerts/media-alerts",
        method: "POST",
        body,
      })
    );
  });
});

/** Доступ к защищённым помощникам HttpClient. */
type AnyClient = {
  instance: HttpClient["instance"];
  request: HttpClient["request"];
  setSecurityData: HttpClient["setSecurityData"];
  mergeRequestParams: (...args: any[]) => any;
  stringifyFormItem: (formItem: unknown) => string;
  createFormData: (input: any) => FormData;
  secure?: unknown;
  format?: unknown;
  securityWorker?: unknown;
  securityData?: unknown;
};

function makeClient(
  config: ConstructorParameters<typeof HttpClient>[0] = {}
): AnyClient {
  return new HttpClient(config) as unknown as AnyClient;
}

const cannedResponse = {
  data: { success: true, result: [1] },
  status: 200,
  statusText: "OK",
  headers: {},
  config: {},
};

function stubAxios(client: AnyClient, response: unknown = cannedResponse) {
  const axiosRequest = vi.fn(async (_config: unknown) => response);

  client.instance.request = axiosRequest as never;

  return axiosRequest;
}

describe("HttpClient: конструктор и setSecurityData", () => {
  it("без конфига ставит базовый URL из getApiBaseUrl (замокан в setup)", () => {
    expect(makeClient().instance.defaults.baseURL).toBe("");
    expect(makeClient({}).instance.defaults.baseURL).toBe("");
  });

  it("явный baseURL не затирается значением по умолчанию", () => {
    expect(
      makeClient({ baseURL: "https://example.test/api" }).instance.defaults
        .baseURL
    ).toBe("https://example.test/api");
  });

  it("сохраняет secure/format/securityWorker как есть", () => {
    const securityWorker = vi.fn(async () => ({}));

    const client = makeClient({
      secure: true,
      format: "blob",
      securityWorker,
    });

    expect((client as AnyClient).secure).toBe(true);
    expect((client as AnyClient).format).toBe("blob");
    expect((client as AnyClient).securityWorker).toBe(securityWorker);
    expect((client as AnyClient).securityData).toBeNull();
  });

  it("setSecurityData пишет и очищает данные", () => {
    const client = makeClient();

    client.setSecurityData("token-1");
    expect((client as AnyClient).securityData).toBe("token-1");

    client.setSecurityData(null);
    expect((client as AnyClient).securityData).toBeNull();
  });
});

describe("HttpClient.mergeRequestParams", () => {
  it("сливает defaults, params1 и params2, заголовки params2 побеждают", () => {
    const client = makeClient();
    const merged = client.mergeRequestParams(
      { method: "get", timeout: 1, headers: { A: "1", Shared: "p1" } },
      { timeout: 2, headers: { B: "2", Shared: "p2" } }
    );

    expect(merged.method).toBe("get");
    expect(merged.timeout).toBe(2);
    expect(merged.headers).toMatchObject({ A: "1", B: "2", Shared: "p2" });
  });

  it("метод берётся из params2, если в params1 его нет; method-заголовки по умолчанию подмешиваются", () => {
    const client = makeClient();

    (client.instance.defaults as any).headers = {
      get: { "X-Default": "get" },
      delete: { "X-Default": "delete" },
      common: {},
    };

    const merged = client.mergeRequestParams(
      {},
      { method: "DELETE", headers: { Own: "yes" } }
    );

    expect(merged.headers).toMatchObject({
      "X-Default": "delete",
      Own: "yes",
    });
  });

  it("работает без params2 и без method", () => {
    const client = makeClient();

    (client.instance.defaults as any).customDefault = "d";

    const merged = client.mergeRequestParams({ headers: { A: "1" } });

    expect(merged.headers).toMatchObject({ A: "1" });
    expect((merged as any).customDefault).toBe("d");
  });
});

describe("HttpClient.stringifyFormItem", () => {
  const client = makeClient();

  it("объекты и массивы сериализует в JSON", () => {
    expect(client.stringifyFormItem({ a: 1 })).toBe('{"a":1}');
    expect(client.stringifyFormItem([1, "two"])).toBe('[1,"two"]');
  });

  it("примитивы приводит к строке", () => {
    expect(client.stringifyFormItem("text")).toBe("text");
    expect(client.stringifyFormItem(42)).toBe("42");
    expect(client.stringifyFormItem(true)).toBe("true");
    expect(client.stringifyFormItem(null)).toBe("null");
    expect(client.stringifyFormItem(undefined)).toBe("undefined");
  });
});

describe("HttpClient.createFormData", () => {
  const client = makeClient();

  it("объект: примитивы строкой, вложенные — JSON", () => {
    const fd = client.createFormData({
      name: "x",
      count: 2,
      nested: { a: 1 },
    });

    expect(fd).toBeInstanceOf(FormData);
    expect(fd.get("name")).toBe("x");
    expect(fd.get("count")).toBe("2");
    expect(fd.get("nested")).toBe('{"a":1}');
  });

  it("уже FormData возвращает как есть", () => {
    const fd = new FormData();

    fd.append("k", "v");

    expect(client.createFormData(fd as never)).toBe(fd);
  });

  it("массив значений повторяет ключ", () => {
    const fd = client.createFormData({ tags: ["a", "b"] });

    expect(fd.getAll("tags")).toEqual(["a", "b"]);
  });

  it("Blob и File кладутся без строковой сериализации", () => {
    const blob = new Blob(["hi"], { type: "text/plain" });
    const fd = client.createFormData({ file: blob, files: [blob, blob] });

    expect(fd.get("file")).toBeInstanceOf(Blob);
    expect(fd.getAll("files")).toHaveLength(2);
    expect(fd.getAll("files")[0]).toBeInstanceOf(Blob);
  });

  it("File из jsdom тоже проходит как файл", () => {
    const file = new File(["hi"], "a.txt", { type: "text/plain" });
    const fd = client.createFormData({ upload: file });

    expect(fd.get("upload")).toBeInstanceOf(File);
  });

  it("null/undefined на входе дают пустую форму", () => {
    expect([...client.createFormData(null as never).entries()]).toEqual([]);
    expect([...client.createFormData(undefined as never).entries()]).toEqual(
      []
    );
  });
});

describe("HttpClient.request", () => {
  it("простой запрос: url/params/responseType/data/content-type и transformResponse", async () => {
    const client = makeClient();
    const axiosRequest = stubAxios(client);

    const result = await client.request({
      path: "/api/x",
      method: "GET",
      query: { q: "1" },
      format: "json",
      type: ContentType.Json,
      body: { a: 1 },
    });

    expect(result).toBe(cannedResponse);
    expect(axiosRequest).toHaveBeenCalledTimes(1);

    const config = axiosRequest.mock.calls[0][0] as any;

    expect(config.url).toBe("/api/x");
    expect(config.params).toEqual({ q: "1" });
    expect(config.responseType).toBe("json");
    expect(config.data).toEqual({ a: 1 });
    expect(config.headers["Content-Type"]).toBe(ContentType.Json);
    expect(config.transformResponse).toEqual([parseResponseBody]);
  });

  it("без type заголовок Content-Type не добавляется", async () => {
    const client = makeClient();
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/api/x", method: "GET" });

    const config = axiosRequest.mock.calls[0][0] as any;

    expect(config.headers["Content-Type"]).toBeUndefined();
    expect(config.params).toBeUndefined();
    expect(config.data).toBeUndefined();
  });

  it("применяет transformResponse к сырому телу конверта", async () => {
    const client = makeClient();
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/api/x", method: "GET" });

    const transform = (axiosRequest.mock.calls[0][0] as any)
      .transformResponse[0] as (raw: unknown) => unknown;

    expect(transform('{"success":true,"result":[1]}')).toMatchObject({
      data: [1],
      result: [1],
    });
    expect(() => transform("<html>spa</html>")).toThrow(/раздачу клиента/);
  });

  it("format из конфига используется, если в запросе не задан, и перекрывается явным", async () => {
    const client = makeClient({ format: "blob" });
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/a", method: "GET" });
    await client.request({ path: "/b", method: "GET", format: "json" });

    expect((axiosRequest.mock.calls[0][0] as any).responseType).toBe("blob");
    expect((axiosRequest.mock.calls[1][0] as any).responseType).toBe("json");
  });

  it("secure без securityWorker не падает и не добавляет заголовков", async () => {
    const client = makeClient();
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/api/x", method: "GET", secure: true });

    expect(axiosRequest).toHaveBeenCalledTimes(1);
  });

  it("secure: worker получает securityData, его заголовки попадают в запрос", async () => {
    const securityWorker = vi.fn(async (_data: unknown) => ({
      headers: { Authorization: "Bearer token" },
    }));
    const client = makeClient({ securityWorker });

    client.setSecurityData("token");
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/api/x", method: "GET", secure: true });

    expect(securityWorker).toHaveBeenCalledWith("token");
    expect((axiosRequest.mock.calls[0][0] as any).headers.Authorization).toBe(
      "Bearer token"
    );
  });

  it("secure из конфига клиента работает без флага в запросе", async () => {
    const securityWorker = vi.fn(async () => ({
      headers: { Authorization: "Bearer t" },
    }));
    const client = makeClient({ secure: true, securityWorker });
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/api/x", method: "GET" });

    expect(securityWorker).toHaveBeenCalledWith(null);
    expect((axiosRequest.mock.calls[0][0] as any).headers.Authorization).toBe(
      "Bearer t"
    );
  });

  it("явный secure:false в запросе отключает worker из конфига", async () => {
    const securityWorker = vi.fn(async () => ({ headers: { A: "1" } }));
    const client = makeClient({ secure: true, securityWorker });
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/api/x", method: "GET", secure: false });

    expect(securityWorker).not.toHaveBeenCalled();
    expect((axiosRequest.mock.calls[0][0] as any).headers.A).toBeUndefined();
  });

  it("worker, вернувший void, не ломает запрос", async () => {
    const securityWorker = vi.fn(async () => undefined);
    const client = makeClient({ securityWorker });
    const axiosRequest = stubAxios(client);

    await client.request({ path: "/api/x", method: "GET", secure: true });

    expect(securityWorker).toHaveBeenCalledTimes(1);
    expect(axiosRequest).toHaveBeenCalledTimes(1);
  });

  it("ошибка worker пробрасывается и запрос не уходит", async () => {
    const securityWorker = vi.fn(async () => {
      throw new Error("worker упал");
    });
    const client = makeClient({ securityWorker });
    const axiosRequest = stubAxios(client);

    await expect(
      client.request({ path: "/api/x", method: "GET", secure: true })
    ).rejects.toThrow("worker упал");
    expect(axiosRequest).not.toHaveBeenCalled();
  });

  it("FormData: объект превращается в FormData, готовый FormData проходит как есть", async () => {
    const client = makeClient();
    const axiosRequest = stubAxios(client);
    const blob = new Blob(["hi"], { type: "text/plain" });

    await client.request({
      path: "/up",
      method: "POST",
      type: ContentType.FormData,
      body: { name: "x", file: blob },
    });

    const first = (axiosRequest.mock.calls[0][0] as any).data;

    expect(first).toBeInstanceOf(FormData);
    expect(first.get("name")).toBe("x");
    expect(first.get("file")).toBeInstanceOf(Blob);

    const ready = new FormData();

    ready.append("k", "v");

    await client.request({
      path: "/up",
      method: "POST",
      type: ContentType.FormData,
      body: ready,
    });

    expect((axiosRequest.mock.calls[1][0] as any).data).toBe(ready);
  });

  it("FormData-content-type с не-объектным телом тело не трогает", async () => {
    const client = makeClient();
    const axiosRequest = stubAxios(client);

    await client.request({
      path: "/up",
      method: "POST",
      type: ContentType.FormData,
      body: "raw" as never,
    });
    await client.request({
      path: "/up",
      method: "POST",
      type: ContentType.FormData,
      body: null as never,
    });

    expect((axiosRequest.mock.calls[0][0] as any).data).toBe("raw");
    expect((axiosRequest.mock.calls[1][0] as any).data).toBeNull();
  });

  it("Text: объект сериализуется в JSON, строка и null проходят как есть", async () => {
    const client = makeClient();
    const axiosRequest = stubAxios(client);

    await client.request({
      path: "/t",
      method: "POST",
      type: ContentType.Text,
      body: { a: 1 },
    });
    await client.request({
      path: "/t",
      method: "POST",
      type: ContentType.Text,
      body: "already" as never,
    });
    await client.request({
      path: "/t",
      method: "POST",
      type: ContentType.Text,
      body: null as never,
    });

    expect((axiosRequest.mock.calls[0][0] as any).data).toBe('{"a":1}');
    expect((axiosRequest.mock.calls[1][0] as any).data).toBe("already");
    expect((axiosRequest.mock.calls[2][0] as any).data).toBeNull();
  });
});

describe("unwrapOperationResult (дополнительно)", () => {
  it("не-конверты проходят по ссылке/значению", () => {
    const arr = [1];
    const obj = { data: [1] };

    expect(unwrapOperationResult(arr)).toBe(arr);
    expect(unwrapOperationResult(obj)).toBe(obj);
    expect(unwrapOperationResult({ success: "yes" })).toEqual({
      success: "yes",
    });
    expect(unwrapOperationResult({ success: 1 })).toEqual({ success: 1 });
    expect(unwrapOperationResult(undefined)).toBeUndefined();
    expect(unwrapOperationResult("text")).toBe("text");
    expect(unwrapOperationResult(42)).toBe(42);
  });

  it("success/result кладёт payload в data и result, сохраняя конверт", () => {
    expect(
      unwrapOperationResult({
        success: true,
        result: [1],
        errorMessage: null,
      })
    ).toEqual({ success: true, result: [1], data: [1], errorMessage: null });
  });

  it("success/data побеждает result, когда отданы оба", () => {
    expect(
      unwrapOperationResult({ success: true, data: [1], result: [2] })
    ).toMatchObject({ data: [1], result: [1] });
  });

  it("data:null не откатывается к result", () => {
    expect(
      unwrapOperationResult({ success: true, data: null, result: [2] })
    ).toMatchObject({ data: null, result: null });
  });

  it("success без payload даёт data/result undefined", () => {
    const parsed = unwrapOperationResult({ success: true }) as any;

    expect(parsed.data).toBeUndefined();
    expect(parsed.result).toBeUndefined();
  });

  it("отказ: errorMessage побеждает message, дальше только message, дальше текст по умолчанию", () => {
    expect(() =>
      unwrapOperationResult({
        success: false,
        errorMessage: "из errorMessage",
        message: "из message",
      })
    ).toThrow("из errorMessage");
    expect(() =>
      unwrapOperationResult({
        success: false,
        errorMessage: null,
        message: "из message",
      })
    ).toThrow("из message");
    expect(() =>
      unwrapOperationResult({ success: false, message: null })
    ).toThrow("Запрос завершился ошибкой на стороне сервиса.");
    expect(() => unwrapOperationResult({ success: false })).toThrow(
      "Запрос завершился ошибкой на стороне сервиса."
    );
  });

  it("отказ: пустой errorMessage не подменяется message (??, не ||)", () => {
    let caught: unknown = null;

    try {
      unwrapOperationResult({
        success: false,
        errorMessage: "",
        message: "не должна показаться",
      });
    } catch (error) {
      caught = error;
    }

    expect(caught).toBeInstanceOf(Error);
    expect((caught as Error).message).toBe("");
  });
});

describe("parseResponseBody (дополнительно)", () => {
  it("не-строка проходит через unwrapOperationResult", () => {
    const arr = [1];

    expect(parseResponseBody(arr)).toBe(arr);
    expect(parseResponseBody(null)).toBeNull();
    expect(parseResponseBody(42)).toBe(42);
    expect(parseResponseBody({ success: true, result: 7 })).toMatchObject({
      data: 7,
      result: 7,
    });
    expect(() =>
      parseResponseBody({ success: false, errorMessage: "нет" })
    ).toThrow("нет");
  });

  it("JSON-строка конверта разбирается, data побеждает result", () => {
    expect(
      parseResponseBody('{"success":true,"data":[1],"result":[2]}')
    ).toMatchObject({ data: [1], result: [1] });
    expect(() =>
      parseResponseBody('{"success":false,"message":"отказ"}')
    ).toThrow("отказ");
  });

  it("JSON-строка без конверта разбирается в значение", () => {
    expect(parseResponseBody('{"a":1}')).toEqual({ a: 1 });
    expect(parseResponseBody("[1,2]")).toEqual([1, 2]);
    expect(parseResponseBody("null")).toBeNull();
  });

  it("не-JSON строка (SyntaxError) возвращается как есть", () => {
    expect(parseResponseBody("просто текст")).toBe("просто текст");
    expect(parseResponseBody("")).toBe("");
    expect(parseResponseBody("<p>фрагмент</p>")).toBe("<p>фрагмент</p>");
  });

  it("SPA fallback: doctype/html с пробелами и в другом регистре отсекается", () => {
    expect(() => parseResponseBody("<!doctype html><html></html>")).toThrow(
      /раздачу клиента/
    );
    expect(() =>
      parseResponseBody("   \n  <!DOCTYPE HTML><html></html>")
    ).toThrow(/эндпоинт отсутствует/);
    expect(() => parseResponseBody("<HTML><body>x</body></HTML>")).toThrow();
  });
});
