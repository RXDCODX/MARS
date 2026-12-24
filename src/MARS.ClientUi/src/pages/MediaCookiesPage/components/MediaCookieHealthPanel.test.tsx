import { fireEvent, screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import type {
  MediaCookieProviderHealthDto,
  MediaCookiesHealthDto,
} from "@/shared/api/manual/youtubeCookies";
import { renderWithProviders } from "@/tests/renderWithProviders";

import MediaCookieHealthPanel from "./MediaCookieHealthPanel";

const youtubeHealth = (
  overrides: Partial<MediaCookieProviderHealthDto> = {}
): MediaCookieProviderHealthDto => ({
  provider: "youtube",
  verdict: "ok",
  summary: "Cookies YouTube работают.",
  actionHint: "Действий не требуется.",
  userscript: {
    lastSeenAtUtc: "2026-12-20T12:00:00Z",
    lastSeenKind: "sync",
    isOnline: true,
    loaderVersion: "1.1.3",
    latestLoaderVersion: "1.1.3",
    loaderOutdated: false,
    scriptRevision: 2,
    activeScriptRevision: 2,
    lastClientLog: null,
  },
  backend: {
    configured: true,
    active: true,
    source: "managed",
    environmentFallbackConfigured: true,
    cookieCount: 12,
    domains: ["youtube.com", "google.com"],
    revision: 3,
    updatedAtUtc: "2026-12-20T10:00:00Z",
    verifiedAtUtc: "2026-12-20T10:05:00Z",
    verificationStatus: "verified",
    verificationMessage: "Cookies проверены через yt-dlp.",
  },
  lastSync: null,
  probe: {},
  tracks: { totalCount: 0, items: [] },
  ...overrides,
});

const yandexHealth = (
  overrides: Partial<MediaCookieProviderHealthDto> = {}
): MediaCookieProviderHealthDto =>
  youtubeHealth({
    provider: "yandex-music",
    verdict: "environment_fallback",
    summary: "Используется резервный файл окружения.",
    actionHint: "Загрузите управляемые cookies.",
    ...overrides,
  });

const healthDto = (
  providers: MediaCookieProviderHealthDto[],
  overrides: Partial<MediaCookiesHealthDto> = {}
): MediaCookiesHealthDto => ({
  providers,
  databaseAvailable: true,
  databaseMessage: undefined,
  ...overrides,
});

const renderPanel = (
  properties: Partial<React.ComponentProps<typeof MediaCookieHealthPanel>> = {}
) =>
  renderWithProviders(
    <MediaCookieHealthPanel
      health={healthDto([youtubeHealth()])}
      loading={false}
      onRetry={vi.fn()}
      {...properties}
    />
  );

describe("MediaCookieHealthPanel", () => {
  it.each([
    ["ok", "Работает", "green"],
    ["attention", "Требует внимания", "gold"],
    ["rejected", "Cookies отклонены", "red"],
    ["verification_unavailable", "Проверка недоступна", "gold"],
    ["unavailable", "Cookies недоступны", "red"],
    ["not_configured", "Не настроено", undefined],
    ["environment_fallback", "Резервный файл", "blue"],
    ["capabilities-missing", "Не хватает прав", "gold"],
  ])("показывает вердикт %s как «%s» с цветом %s", (verdict, label, color) => {
    renderPanel({
      health: healthDto([youtubeHealth({ verdict })]),
    });

    const text = screen.getByText(label);
    const badge = text.closest(".ant-badge");

    expect(badge).toBeTruthy();

    if (color) {
      expect(badge?.querySelector(`.ant-badge-color-${color}`)).toBeTruthy();
    } else {
      expect(badge?.querySelector('[class*="ant-badge-color-"]')).toBeNull();
    }
  });

  it("переключает провайдера мышью и с клавиатуры, сохраняя aria-selected", () => {
    renderPanel({
      health: healthDto([
        youtubeHealth({ summary: "Сводка YouTube." }),
        yandexHealth({ summary: "Сводка Яндекс.Музыки." }),
      ]),
    });

    const tablist = screen.getByRole("tablist", {
      name: "Провайдер состояния связки",
    });
    const youtubeTab = within(tablist).getByRole("tab", { name: "YouTube" });
    const yandexTab = within(tablist).getByRole("tab", {
      name: "Яндекс.Музыка",
    });

    expect(youtubeTab.getAttribute("aria-selected")).toBe("true");
    expect(yandexTab.getAttribute("aria-selected")).toBe("false");
    expect(screen.getByText("Сводка YouTube.")).toBeTruthy();
    expect(screen.queryByText("Сводка Яндекс.Музыки.")).toBeNull();

    fireEvent.click(yandexTab);

    expect(youtubeTab.getAttribute("aria-selected")).toBe("false");
    expect(yandexTab.getAttribute("aria-selected")).toBe("true");
    expect(screen.getByText("Сводка Яндекс.Музыки.")).toBeTruthy();
    expect(screen.queryByText("Сводка YouTube.")).toBeNull();

    youtubeTab.focus();
    fireEvent.keyDown(youtubeTab, { key: "ArrowRight" });

    expect(yandexTab.getAttribute("aria-selected")).toBe("true");
    expect(document.activeElement).toBe(yandexTab);

    fireEvent.keyDown(yandexTab, { key: "ArrowLeft" });

    expect(youtubeTab.getAttribute("aria-selected")).toBe("true");
    expect(screen.getByRole("tabpanel")).toBeTruthy();
  });

  it("показывает цепочку из четырёх этапов и все сообщения обычным текстом", () => {
    const health = healthDto([
      youtubeHealth({
        summary: "Краткий итог состояния.",
        actionHint: "Обновите cookies в браузере.",
        userscript: {
          lastSeenAtUtc: "2026-12-20T12:00:00Z",
          lastSeenKind: "sync",
          isOnline: true,
          loaderVersion: "1.1.2",
          latestLoaderVersion: "1.1.3",
          loaderOutdated: true,
          scriptRevision: 5,
          activeScriptRevision: 6,
          lastClientLog: {
            occurredAtUtc: "2026-12-20T12:01:00Z",
            level: "warning",
            action: "sync-failed",
            message: "Клиентское сообщение об ошибке",
          },
        },
        backend: {
          configured: true,
          active: true,
          source: "managed",
          environmentFallbackConfigured: true,
          cookieCount: 12,
          domains: ["youtube.com", "google.com"],
          revision: 7,
          updatedAtUtc: "2026-12-20T10:00:00Z",
          verifiedAtUtc: "2026-12-20T10:05:00Z",
          verificationStatus: "verified",
          verificationMessage: "Сохранённый jar прошёл проверку.",
        },
        lastSync: {
          occurredAtUtc: "2026-12-20T11:00:00Z",
          outcome: "saved",
          message: "Синхронизация сохранила cookies.",
          cookieCount: 5,
          domains: ["youtube.com"],
          revision: 7,
          matchesStoredJar: false,
        },
        probe: {
          probedAtUtc: "2026-12-20T11:30:00Z",
          source: "managed",
          scope: "candidate",
          outcome: "failed",
          stage: "canary",
          failedTarget: {
            label: "Проблемный трек",
            safeUrl: "https://example.com/track",
          },
          message: "Проба упала на canary-этапе.",
        },
        tracks: {
          totalCount: 6,
          items: [
            {
              label: "Трек с ссылкой",
              safeUrl: "https://example.com/watch?v=1",
              failureCount: 3,
              firstFailedAtUtc: "2026-12-19T10:00:00Z",
              lastFailedAtUtc: "2026-12-20T09:00:00Z",
              lastCheckedAtUtc: "2026-12-20T10:00:00Z",
              lastOutcome: "failed",
              lastError: "yt-dlp вернул ошибку формата.",
            },
            {
              label: "Трек без ссылки",
              failureCount: 2,
              firstFailedAtUtc: "2026-12-19T11:00:00Z",
              lastFailedAtUtc: "2026-12-20T08:00:00Z",
              lastCheckedAtUtc: null,
              lastOutcome: null,
              lastError: "Ошибка без ссылки",
            },
            {
              label: "Трек 3",
              failureCount: 1,
              firstFailedAtUtc: "2026-12-19T12:00:00Z",
              lastFailedAtUtc: "2026-12-20T07:00:00Z",
            },
            {
              label: "Трек 4",
              failureCount: 1,
              firstFailedAtUtc: "2026-12-19T13:00:00Z",
              lastFailedAtUtc: "2026-12-20T06:00:00Z",
            },
            {
              label: "Трек 5",
              failureCount: 1,
              firstFailedAtUtc: "2026-12-19T14:00:00Z",
              lastFailedAtUtc: "2026-12-20T05:00:00Z",
            },
            {
              label: "Трек 6 не показан",
              failureCount: 1,
              firstFailedAtUtc: "2026-12-19T15:00:00Z",
              lastFailedAtUtc: "2026-12-20T04:00:00Z",
            },
          ],
        },
      }),
    ]);
    const view = renderPanel({ health });

    expect(
      screen.getByRole("region", { name: "Состояние связки" })
    ).toHaveAttribute("aria-busy", "false");
    expect(screen.getByText("Краткий итог состояния.")).toBeTruthy();
    expect(screen.getByText("Обновите cookies в браузере.")).toBeTruthy();

    const stages = screen.getByTestId("media-cookie-health-stages");

    expect(stages.tagName).toBe("OL");
    expect(stages.querySelectorAll(":scope > li")).toHaveLength(4);
    expect(within(stages).getAllByRole("heading", { level: 3 })).toHaveLength(
      4
    );

    expect(screen.getByText("На связи")).toBeTruthy();
    expect(
      screen.getByText("Установлена 1.1.2, актуальная 1.1.3")
    ).toBeTruthy();
    expect(screen.getByText(/Ревизия скрипта: #5/)).toBeTruthy();
    expect(screen.getByText(/Активная ревизия: #6/)).toBeTruthy();
    expect(screen.getByText("Клиентское сообщение об ошибке")).toBeTruthy();
    expect(screen.getByText(/sync-failed/)).toBeTruthy();

    expect(screen.getByText(/Управляемые cookies MARS/)).toBeTruthy();
    expect(screen.getByText(/Cookies в файле:/)).toBeTruthy();
    expect(screen.getByText(/youtube\.com, google\.com/)).toBeTruthy();
    expect(screen.getAllByText("#7")).toHaveLength(2);
    expect(screen.getByText("Синхронизация сохранила cookies.")).toBeTruthy();
    expect(screen.getByText("Отличается от сохранённого")).toBeTruthy();

    expect(screen.getByText("candidate")).toBeTruthy();
    expect(screen.getByText("canary")).toBeTruthy();
    expect(screen.getByText("Проба упала на canary-этапе.")).toBeTruthy();
    expect(screen.getByText("Пройдена")).toBeTruthy();
    expect(screen.getByText("Сохранённый jar прошёл проверку.")).toBeTruthy();

    const probeLink = screen.getByRole("link", { name: /Проблемный трек/ });
    expect(probeLink.getAttribute("href")).toBe("https://example.com/track");
    expect(probeLink.getAttribute("target")).toBe("_blank");
    expect(probeLink.getAttribute("rel")).toBe("noopener noreferrer");
    expect(
      probeLink.getAttribute("aria-label") ?? probeLink.textContent
    ).toContain("откроется в новой вкладке");

    const trackLink = screen.getByRole("link", { name: /Трек с ссылкой/ });
    expect(trackLink.getAttribute("href")).toBe(
      "https://example.com/watch?v=1"
    );
    expect(trackLink.getAttribute("target")).toBe("_blank");
    expect(trackLink.getAttribute("rel")).toBe("noopener noreferrer");

    const trackWithoutLink = screen.getByText("Трек без ссылки");
    expect(trackWithoutLink.closest("a")).toBeNull();
    expect(screen.getByText("Ошибка без ссылки")).toBeTruthy();
    expect(screen.getByText("Запомнено проблемных треков: 6")).toBeTruthy();
    expect(screen.getByRole("link", { name: /Трек с ссылкой/ })).toBeTruthy();
    expect(screen.getByText("Трек 5")).toBeTruthy();
    expect(screen.queryByText("Трек 6 не показан")).toBeNull();
    expect(view.container.querySelector("[aria-live]")).toBeNull();
  });

  it("показывает пустые состояния этапов без треков, синка и пробы", () => {
    renderPanel({
      health: healthDto([
        youtubeHealth({
          userscript: {
            lastSeenAtUtc: null,
            lastSeenKind: null,
            isOnline: false,
            loaderVersion: null,
            latestLoaderVersion: "1.1.3",
            loaderOutdated: false,
            scriptRevision: null,
            activeScriptRevision: null,
            lastClientLog: null,
          },
          backend: {
            ...youtubeHealth().backend,
            verifiedAtUtc: null,
            verificationStatus: "never",
            verificationMessage: null,
          },
          lastSync: null,
          probe: {},
          tracks: { totalCount: 0, items: [] },
        }),
      ]),
    });

    expect(screen.getByText("Не виден")).toBeTruthy();
    expect(screen.getByText("Версия загрузчика не сообщается.")).toBeTruthy();
    expect(
      screen.getByText("Синхронизаций из userscript ещё не было.")
    ).toBeTruthy();
    expect(screen.getByText("Проб ещё не было.")).toBeTruthy();
    expect(
      screen.getByText(
        "Canary-треков пока нет: они появятся после реальных ошибок yt-dlp при активных cookies"
      )
    ).toBeTruthy();
    expect(screen.getByText("Не выполнялась")).toBeTruthy();
    expect(screen.queryByRole("link")).toBeNull();
  });

  it("показывает «Нет свежих сигналов» и сравнение недоступно без сохранённого jar", () => {
    renderPanel({
      health: healthDto([
        youtubeHealth({
          userscript: {
            ...youtubeHealth().userscript,
            isOnline: false,
            lastSeenAtUtc: "2026-12-20T08:00:00Z",
            loaderVersion: "1.1.3",
            loaderOutdated: false,
          },
          lastSync: {
            occurredAtUtc: "2026-12-20T08:00:00Z",
            outcome: "saved",
            message: "Синк без сравнения.",
            cookieCount: null,
            domains: [],
            revision: null,
            matchesStoredJar: null,
          },
        }),
      ]),
    });

    expect(screen.getByText("Нет свежих сигналов")).toBeTruthy();
    expect(screen.getByText("Сравнение недоступно")).toBeTruthy();
    expect(screen.getByText("Синк без сравнения.")).toBeTruthy();
  });

  it("показывает загрузку, ошибку с повторной попыткой и оставляет устаревшие данные", () => {
    const onRetry = vi.fn();

    const { rerender } = renderWithProviders(
      <MediaCookieHealthPanel loading onRetry={onRetry} />
    );

    expect(screen.getByText("Загрузка состояния связки...")).toBeTruthy();
    expect(
      screen.getByRole("region", { name: "Состояние связки" })
    ).toHaveAttribute("aria-busy", "true");

    rerender(
      <MediaCookieHealthPanel
        loading={false}
        error={new Error("Сеть недоступна")}
        onRetry={onRetry}
      />
    );

    expect(
      screen.getByText("Не удалось загрузить состояние связки")
    ).toBeTruthy();
    expect(screen.getByText("Сеть недоступна")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));
    expect(onRetry).toHaveBeenCalledTimes(1);

    rerender(
      <MediaCookieHealthPanel
        health={healthDto([youtubeHealth()])}
        loading={false}
        error={new Error("Сервис временно недоступен")}
        onRetry={onRetry}
      />
    );

    expect(screen.getByText("Cookies YouTube работают.")).toBeTruthy();
    expect(
      screen.getByText("Не удалось обновить состояние связки")
    ).toBeTruthy();
    expect(screen.getByText("Сервис временно недоступен")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));
    expect(onRetry).toHaveBeenCalledTimes(2);
  });

  it("не показывает зелёный ok при недоступной БД", () => {
    renderPanel({
      health: healthDto([youtubeHealth({ verdict: "ok" })], {
        databaseAvailable: false,
      }),
    });

    expect(screen.getByText("Cookies недоступны")).toBeTruthy();
    expect(screen.queryByText("Работает")).toBeNull();
    expect(document.querySelector(".ant-badge-color-green")).toBeNull();
  });

  it("показывает пустое состояние, если провайдера нет в ответе", () => {
    renderPanel({ health: healthDto([]) });

    expect(
      screen.getByText(
        "Сервис не вернул состояние связки для этого провайдера."
      )
    ).toBeTruthy();
  });
});
