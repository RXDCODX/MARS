import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type {
  MediaCookieHealthCapabilityDto,
  MediaCookieHealthUserscriptDto,
  MediaCookieProviderHealthDto,
  MediaCookiesHealthDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { renderWithProviders } from "@/tests/renderWithProviders";

import MediaCookieUserscriptPanel from "./MediaCookieUserscriptPanel";

const CAPABILITY_KEYS = [
  "gm-cookie",
  "gm-xmlhttp-request",
  "gm-get-value",
  "gm-set-value",
  "gm-notification",
  "gm-register-menu-command",
  "unsafe-window",
] as const;

const capabilities = (
  overrides: Partial<Record<(typeof CAPABILITY_KEYS)[number], boolean>> = {}
): MediaCookieHealthCapabilityDto[] =>
  CAPABILITY_KEYS.map(key => ({
    key,
    available: overrides[key] ?? true,
  }));

const userscript = (
  overrides: Partial<MediaCookieHealthUserscriptDto> = {}
): MediaCookieHealthUserscriptDto => ({
  lastSeenAtUtc: "2026-12-20T12:00:00Z",
  lastSeenKind: "heartbeat",
  isOnline: true,
  loaderVersion: "1.1.3",
  latestLoaderVersion: "1.1.3",
  loaderOutdated: false,
  scriptRevision: 2,
  activeScriptRevision: 2,
  capabilities: capabilities(),
  syncRequestPending: false,
  pingPending: false,
  lastClientLog: null,
  ...overrides,
});

const providerHealth = (
  provider: "youtube" | "yandex-music",
  overrides: Partial<MediaCookieProviderHealthDto> = {}
): MediaCookieProviderHealthDto => ({
  provider,
  verdict: "ok",
  summary: "Cookies работают.",
  actionHint: null,
  userscript: userscript(),
  backend: {
    configured: true,
    active: true,
    source: "managed",
    environmentFallbackConfigured: true,
    cookieCount: 12,
    domains: ["youtube.com"],
    revision: 3,
    updatedAtUtc: "2026-12-20T10:00:00Z",
    verifiedAtUtc: "2026-12-20T10:05:00Z",
    verificationStatus: "verified",
    verificationMessage: "Cookies проверены.",
  },
  lastSync: null,
  probe: {},
  tracks: { totalCount: 0, items: [] },
  ...overrides,
});

const healthDto = (
  providers: MediaCookieProviderHealthDto[] = [
    providerHealth("youtube"),
    providerHealth("yandex-music"),
  ]
): MediaCookiesHealthDto => ({
  providers,
  databaseAvailable: true,
  databaseMessage: undefined,
});

const createApi = () => {
  const apiMocks = {
    requestUserscriptSync: vi.fn().mockResolvedValue({
      success: true,
      errorMessage: undefined,
      statusCode: 200,
    }),
    pingUserscript: vi.fn().mockResolvedValue({
      success: true,
      errorMessage: undefined,
      statusCode: 200,
    }),
    getUserscriptLoader: vi.fn().mockResolvedValue("// ==UserScript==\n"),
  };

  return { apiMocks, api: apiMocks as unknown as YouTubeCookiesApi };
};

const renderPanel = (
  properties: Partial<
    React.ComponentProps<typeof MediaCookieUserscriptPanel>
  > = {}
) => {
  const { api, apiMocks } = createApi();
  const onRetry = vi.fn();
  const onRefresh = vi.fn();

  const view = renderWithProviders(
    <MediaCookieUserscriptPanel
      api={api}
      health={healthDto()}
      loading={false}
      onRetry={onRetry}
      onRefresh={onRefresh}
      {...properties}
    />
  );

  return { apiMocks, onRetry, onRefresh, view };
};

const cardOf = (provider: "youtube" | "yandex-music") =>
  screen.getByTestId(`media-cookie-userscript-card-${provider}`);

describe("MediaCookieUserscriptPanel", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("показывает загрузку и ошибку health с повтором", () => {
    const loadingView = renderPanel({
      health: undefined,
      loading: true,
    });

    expect(screen.getByTestId("media-cookie-userscript-panel")).toBeTruthy();
    expect(screen.getByText("Загрузка состояния userscript...")).toBeTruthy();
    expect(
      screen.getByTestId("media-cookie-userscript-installation")
    ).toBeTruthy();
    expect(screen.getByTestId("media-cookie-userscript-loader")).toBeTruthy();
    expect(loadingView.apiMocks.requestUserscriptSync).not.toHaveBeenCalled();

    loadingView.view.unmount();

    const errorView = renderPanel({
      health: undefined,
      loading: false,
      error: new Error("health недоступен"),
    });

    expect(
      screen.getByText("Не удалось загрузить состояние userscript")
    ).toBeTruthy();
    expect(
      screen.getByTestId("media-cookie-userscript-installation")
    ).toBeTruthy();
    expect(screen.getByTestId("media-cookie-userscript-loader")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));
    expect(errorView.onRetry).toHaveBeenCalledTimes(1);
  });

  it("показывает связь, актуальную версию, права, синхронизацию и client-log", () => {
    renderPanel({
      health: healthDto([
        providerHealth("youtube", {
          userscript: userscript({
            lastClientLog: {
              occurredAtUtc: "2026-12-20T12:01:00Z",
              level: "warning",
              action: "heartbeat",
              message: "Права проверены частично.",
            },
          }),
          lastSync: {
            occurredAtUtc: "2026-12-20T11:55:00Z",
            outcome: "saved",
            message: "Cookies синхронизированы.",
            cookieCount: 14,
            domains: ["youtube.com"],
            revision: 3,
            matchesStoredJar: true,
          },
        }),
        providerHealth("yandex-music"),
      ]),
    });

    const youtube = cardOf("youtube");
    expect(within(youtube).getByText("На связи")).toBeTruthy();
    expect(
      youtube.querySelector('time[datetime="2026-12-20T12:00:00Z"]')
    ).not.toBeNull();
    expect(within(youtube).getAllByText(/heartbeat/)).toHaveLength(2);
    expect(within(youtube).getByText("актуальна")).toBeTruthy();
    expect(within(youtube).getByText("Версия userscript: 1.1.3.")).toBeTruthy();
    expect(
      within(youtube).getByText("Ревизия скрипта #2 совпадает с активной.")
    ).toBeTruthy();
    expect(
      within(youtube).getByTestId(
        "media-cookie-userscript-capabilities-youtube"
      )
    ).toBeTruthy();

    for (const key of CAPABILITY_KEYS) {
      const item = within(youtube).getByTestId(
        `media-cookie-userscript-capability-youtube-${key}`
      );

      expect(within(item).getByText("✓")).toBeTruthy();
      expect(within(item).getByText("доступно")).toBeTruthy();
    }

    expect(
      within(youtube).getAllByText(/обязательное/).length
    ).toBeGreaterThanOrEqual(4);
    expect(
      within(youtube).queryByTestId(
        "media-cookie-userscript-missing-capabilities-youtube"
      )
    ).toBeNull();

    const lastSync = within(youtube).getByTestId(
      "media-cookie-userscript-last-sync-youtube"
    );
    expect(within(lastSync).getByText("saved")).toBeTruthy();
    expect(
      within(lastSync).getByText("Cookies синхронизированы.")
    ).toBeTruthy();
    expect(within(lastSync).getByText("14")).toBeTruthy();
    expect(within(lastSync).getByText("#3")).toBeTruthy();
    expect(within(lastSync).getByText("Совпадает с сохранённым")).toBeTruthy();

    const clientLog = within(youtube).getByTestId(
      "media-cookie-userscript-client-log-youtube"
    );
    expect(within(clientLog).getByText(/Предупреждение/)).toBeTruthy();
    expect(within(clientLog).getByText(/heartbeat/)).toBeTruthy();
    expect(
      within(clientLog).getByText("Права проверены частично.")
    ).toBeTruthy();

    expect(
      within(cardOf("yandex-music")).queryByTestId(
        "media-cookie-userscript-last-sync-yandex-music"
      )
    ).toBeNull();
    expect(
      within(cardOf("yandex-music")).getByText(
        "Синхронизаций из userscript ещё не было."
      )
    ).toBeTruthy();
  });

  it("показывает офлайн, устаревший userscript, расхождение ревизии и нехватку прав", () => {
    renderPanel({
      health: healthDto([
        providerHealth("youtube"),
        providerHealth("yandex-music", {
          userscript: userscript({
            isOnline: false,
            lastSeenAtUtc: null,
            lastSeenKind: null,
            loaderVersion: "1.1.3",
            latestLoaderVersion: "1.1.4",
            loaderOutdated: true,
            scriptRevision: 1,
            activeScriptRevision: 2,
            capabilities: capabilities({
              "gm-cookie": false,
              "gm-xmlhttp-request": false,
            }),
          }),
        }),
      ]),
    });

    const yandex = cardOf("yandex-music");
    expect(within(yandex).getByText("Нет связи")).toBeTruthy();
    expect(within(yandex).getByText("Сигналов ещё не было.")).toBeTruthy();
    expect(within(yandex).getByText("устарела")).toBeTruthy();
    expect(
      within(yandex).getByText(
        "Установлена 1.1.3, актуальная 1.1.4 — обновите userscript."
      )
    ).toBeTruthy();
    expect(
      within(yandex).getByText("Ревизия скрипта #1 отличается от активной #2.")
    ).toBeTruthy();
    expect(
      within(yandex).getByTestId(
        "media-cookie-userscript-revision-warning-yandex-music"
      )
    ).toBeTruthy();

    const missing = within(yandex).getByTestId(
      "media-cookie-userscript-missing-capabilities-yandex-music"
    );
    expect(missing.textContent).toContain("Не хватает прав:");
    expect(missing.textContent).toContain("GM_cookie");
    expect(missing.textContent).toContain("GM_xmlhttpRequest");

    const gmCookie = within(yandex).getByTestId(
      "media-cookie-userscript-capability-yandex-music-gm-cookie"
    );
    expect(within(gmCookie).getByText("✗")).toBeTruthy();
    expect(within(gmCookie).getByText("недоступно")).toBeTruthy();
    const optional = within(yandex).getByTestId(
      "media-cookie-userscript-capability-yandex-music-gm-notification"
    );
    expect(within(optional).getByText("✓")).toBeTruthy();
  });

  it("сообщает, что права ещё не переданы, и обрабатывает отсутствие данных", () => {
    renderPanel({
      health: healthDto([
        providerHealth("youtube", {
          userscript: userscript({
            loaderVersion: null,
            scriptRevision: null,
            activeScriptRevision: null,
            capabilities: null,
          }),
        }),
      ]),
    });

    const youtube = cardOf("youtube");
    expect(
      within(youtube).getByText(
        "Права ещё не переданы скриптом — обновите userscript или откройте страницу с ним."
      )
    ).toBeTruthy();
    expect(within(youtube).getByText("версия не сообщается")).toBeTruthy();
    expect(
      within(youtube).getByText("Версия userscript не сообщается.")
    ).toBeTruthy();
    expect(
      within(youtube).getByText("Ревизия скрипта не сообщается.")
    ).toBeTruthy();
    expect(
      within(cardOf("yandex-music")).getByText(
        "Сервис не вернул состояние userscript для этого провайдера."
      )
    ).toBeTruthy();
  });

  it("показывает disabled-кнопки и подсказки, пока запросы ещё не выполнены скриптом", () => {
    renderPanel({
      health: healthDto([
        providerHealth("youtube", {
          userscript: userscript({
            syncRequestPending: true,
            pingPending: true,
          }),
        }),
      ]),
    });

    const youtube = cardOf("youtube");
    expect(
      within(youtube).getByRole("button", {
        name: "Синхронизировать cookies",
      })
    ).toBeDisabled();
    expect(
      within(youtube).getByRole("button", {
        name: "Проверить связь и права",
      })
    ).toBeDisabled();
    expect(
      within(youtube).getByText("Запрос отправлен, ждём скрипт…")
    ).toBeTruthy();
    expect(within(youtube).getByText("Проверяем связь и права…")).toBeTruthy();
  });

  it("запрашивает синхронизацию и проверку связи, показывает прогресс и обновляет health", async () => {
    const syncDeferred = Promise.withResolvers<{
      success: boolean;
      errorMessage?: string;
    }>();
    const pingDeferred = Promise.withResolvers<{
      success: boolean;
      errorMessage?: string;
    }>();
    const { apiMocks, onRefresh } = renderPanel({
      health: healthDto([providerHealth("youtube")]),
    });

    apiMocks.requestUserscriptSync.mockReturnValueOnce(syncDeferred.promise);
    apiMocks.pingUserscript.mockReturnValueOnce(pingDeferred.promise);

    const youtube = cardOf("youtube");
    const syncButton = within(youtube).getByRole("button", {
      name: "Синхронизировать cookies",
    });
    const pingButton = within(youtube).getByRole("button", {
      name: "Проверить связь и права",
    });

    fireEvent.click(syncButton);

    expect(apiMocks.requestUserscriptSync).toHaveBeenCalledWith("youtube");
    expect(syncButton).toBeDisabled();
    expect(pingButton).toBeDisabled();
    expect(
      within(youtube).getByText("Отправляем запрос синхронизации…")
    ).toBeTruthy();

    syncDeferred.resolve({ success: true });

    expect(
      await within(youtube).findByText("Запрос синхронизации отправлен")
    ).toBeTruthy();
    expect(onRefresh).toHaveBeenCalledTimes(1);
    expect(syncButton).not.toBeDisabled();

    fireEvent.click(pingButton);

    expect(apiMocks.pingUserscript).toHaveBeenCalledWith("youtube");
    expect(
      within(youtube).getByText("Отправляем запрос проверки…")
    ).toBeTruthy();

    pingDeferred.resolve({ success: true });

    expect(
      await within(youtube).findByText("Запрос проверки отправлен")
    ).toBeTruthy();
    expect(onRefresh).toHaveBeenCalledTimes(2);
  });

  it("показывает ошибку отклонённого запроса и сетевую ошибку без refresh", async () => {
    const { apiMocks, onRefresh } = renderPanel({
      health: healthDto([providerHealth("youtube")]),
    });

    apiMocks.requestUserscriptSync.mockResolvedValueOnce({
      success: false,
      errorMessage: "Скрипт не зарегистрирован.",
      statusCode: 400,
    });
    apiMocks.pingUserscript.mockRejectedValueOnce(
      new Error("Сервис недоступен.")
    );

    const youtube = cardOf("youtube");

    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Синхронизировать cookies",
      })
    );

    expect(
      await within(youtube).findByText("Скрипт не зарегистрирован.")
    ).toBeTruthy();
    expect(
      within(youtube).getByText("Запрос синхронизации не отправлен")
    ).toBeTruthy();

    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Проверить связь и права",
      })
    );

    expect(await within(youtube).findByText("Сервис недоступен.")).toBeTruthy();
    expect(
      within(youtube).getByText("Запрос проверки не отправлен")
    ).toBeTruthy();
    await waitFor(() => {
      expect(onRefresh).not.toHaveBeenCalled();
    });
  });

  it("размещает блок установки и обновления userscript на панели", () => {
    renderPanel();

    expect(
      screen.getByTestId("media-cookie-userscript-installation")
    ).toBeTruthy();
    expect(screen.getByTestId("media-cookie-userscript-loader")).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Userscript сбора cookies" })
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Установить userscript" })
    ).toBeTruthy();
  });
});
