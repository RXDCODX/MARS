import {
  act,
  fireEvent,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useServiceApiKeyModal } from "@/components/ServiceApiKey";
import {
  type MediaCookieOperationResultDto,
  type MediaCookieProviderHealthDto,
  type MediaCookieProviderStatusDto,
  MediaCookiesHttpError,
  type MediaCookiesHealthDto,
  type MediaCookiesStatusDto,
} from "@/shared/api/manual/youtubeCookies";
import { setServiceApiKey } from "@/shared/api/serviceApiKey";
import { renderWithProviders } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  getStatus: vi.fn(),
  getHealth: vi.fn(),
  upload: vi.fn(),
  remove: vi.fn(),
  verify: vi.fn(),
  getUserscript: vi.fn(),
  saveUserscript: vi.fn(),
  resetUserscript: vi.fn(),
  getUserscriptRevisions: vi.fn(),
  getUserscriptRevision: vi.fn(),
  restoreUserscriptRevision: vi.fn(),
  setUserscriptRevisionPinned: vi.fn(),
  getLogs: vi.fn(),
  getUserscriptLoader: vi.fn(),
  requestUserscriptSync: vi.fn(),
  pingUserscript: vi.fn(),
}));

vi.mock("@/shared/api/manual/youtubeCookies", async importOriginal => {
  const actual =
    await importOriginal<typeof import("@/shared/api/manual/youtubeCookies")>();

  return {
    ...actual,
    YouTubeCookiesApi: class {
      getStatus = mocks.getStatus;
      getHealth = mocks.getHealth;
      upload = mocks.upload;
      remove = mocks.remove;
      verify = mocks.verify;
      getUserscript = mocks.getUserscript;
      saveUserscript = mocks.saveUserscript;
      resetUserscript = mocks.resetUserscript;
      getUserscriptRevisions = mocks.getUserscriptRevisions;
      getUserscriptRevision = mocks.getUserscriptRevision;
      restoreUserscriptRevision = mocks.restoreUserscriptRevision;
      setUserscriptRevisionPinned = mocks.setUserscriptRevisionPinned;
      getLogs = mocks.getLogs;
      getUserscriptLoader = mocks.getUserscriptLoader;
      requestUserscriptSync = mocks.requestUserscriptSync;
      pingUserscript = mocks.pingUserscript;
    },
  };
});

vi.mock("./components/MediaCookieCodeEditor", () => ({
  default: (properties: {
    value: string;
    onChange?: (value: string) => void;
    readOnly?: boolean;
    ariaLabel: string;
    ariaDescribedBy?: string;
    minHeight?: number;
  }) => (
    <textarea
      aria-label={properties.ariaLabel}
      aria-describedby={properties.ariaDescribedBy}
      value={properties.value}
      readOnly={properties.readOnly}
      onChange={event => properties.onChange?.(event.currentTarget.value)}
    />
  ),
}));

import MediaCookiesPage from "./MediaCookiesPage";

const youtubeStatus = (
  overrides: Partial<MediaCookieProviderStatusDto> = {}
): MediaCookieProviderStatusDto => ({
  provider: "youtube",
  configured: true,
  active: true,
  source: "managed",
  updatedAt: "2026-12-20T10:00:00Z",
  verifiedAt: "2026-12-20T10:05:00Z",
  verificationStatus: "verified",
  verificationMessage: "Cookies проверены через yt-dlp.",
  cookieCount: 12,
  probeTargetCount: 2,
  domains: ["youtube.com", "google.com"],
  revision: 3,
  environmentFallbackConfigured: true,
  ...overrides,
});

const yandexStatus = (
  overrides: Partial<MediaCookieProviderStatusDto> = {}
): MediaCookieProviderStatusDto => ({
  provider: "yandex-music",
  configured: false,
  active: true,
  source: "environment",
  updatedAt: undefined,
  verifiedAt: undefined,
  verificationStatus: "never",
  verificationMessage: undefined,
  cookieCount: 0,
  probeTargetCount: 0,
  domains: [],
  revision: 0,
  environmentFallbackConfigured: true,
  ...overrides,
});

const statusDto = (
  overrides: Partial<MediaCookiesStatusDto> = {}
): MediaCookiesStatusDto => ({
  providers: [youtubeStatus(), yandexStatus()],
  databaseAvailable: true,
  databaseMessage: undefined,
  ...overrides,
});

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
    userscript: {
      ...youtubeHealth().userscript,
      isOnline: false,
      lastSeenAtUtc: null,
      lastSeenKind: null,
    },
    backend: {
      ...youtubeHealth().backend,
      configured: false,
      source: "environment",
      cookieCount: 0,
      domains: [],
      revision: 0,
      updatedAtUtc: null,
      verifiedAtUtc: null,
      verificationStatus: "never",
      verificationMessage: null,
    },
    ...overrides,
  });

const healthDto = (
  overrides: Partial<MediaCookiesHealthDto> = {}
): MediaCookiesHealthDto => ({
  providers: [youtubeHealth(), yandexHealth()],
  databaseAvailable: true,
  databaseMessage: undefined,
  ...overrides,
});

const envelope = <T,>(result: T) => ({
  success: true,
  result,
  errorMessage: undefined,
  statusCode: 200,
});

const operationResult = (
  overrides: Partial<MediaCookieOperationResultDto> = {}
): MediaCookieOperationResultDto => ({
  succeeded: true,
  outcome: "saved",
  message: "Cookies проверены и сохранены.",
  status: statusDto(),
  ...overrides,
});

const failureEnvelope = (result: MediaCookieOperationResultDto) => ({
  success: false,
  result,
  errorMessage: result.message,
  statusCode: 400,
});

const renderPage = () => renderWithProviders(<MediaCookiesPage />);

const waitForCards = async () => {
  await screen.findByTestId("media-cookie-provider-youtube");
  await screen.findByTestId("media-cookie-provider-yandex-music");
};

const openTab = (tab: string) => {
  fireEvent.click(screen.getByTestId(`media-cookies-tab-${tab}`));
};

const openProviders = async () => {
  await waitForCards();
  openTab("cookies");
};

const cardOf = (provider: "youtube" | "yandex-music") =>
  screen.getByTestId(`media-cookie-provider-${provider}`);

const selectFile = (provider: "youtube" | "yandex-music", file: File) => {
  const input = within(cardOf(provider)).getByLabelText(
    "Файл Netscape cookies.txt"
  );

  fireEvent.change(input, { target: { files: [file] } });
};

const deferred = <T,>() => Promise.withResolvers<T>();

const cookieFile = (
  content = "# Netscape HTTP Cookie File\n",
  name = "cookies.txt"
) => new File([content], name, { type: "text/plain" });

describe("MediaCookiesPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
    useServiceApiKeyModal.setState({ isOpen: false });
    mocks.getStatus.mockResolvedValue(envelope(statusDto()));
    mocks.getHealth.mockResolvedValue(envelope(healthDto()));
    mocks.upload.mockResolvedValue(envelope(operationResult()));
    mocks.remove.mockResolvedValue(
      envelope(
        operationResult({
          outcome: "deleted",
          message: "Cookies удалены.",
          status: statusDto({
            providers: [
              youtubeStatus({
                configured: false,
                active: true,
                source: "environment",
                cookieCount: 0,
                domains: [],
                updatedAt: undefined,
                verifiedAt: undefined,
                verificationStatus: "never",
                verificationMessage: undefined,
                revision: 0,
              }),
              yandexStatus(),
            ],
          }),
        })
      )
    );
    mocks.verify.mockResolvedValue(
      envelope(
        operationResult({
          outcome: "verified",
          message: "Cookies проверены через yt-dlp.",
        })
      )
    );

    const activeUserscript = {
      revision: 2,
      content: "return 1;\n",
      isBuiltin: false,
      isPinned: false,
      updatedAtUtc: "2026-12-20T12:00:00Z",
      sizeBytes: 10,
    };

    mocks.getUserscript.mockResolvedValue(envelope(activeUserscript));
    mocks.saveUserscript.mockResolvedValue(
      envelope({ ...activeUserscript, revision: 3, content: "return 2;\n" })
    );
    mocks.resetUserscript.mockResolvedValue(
      envelope({
        ...activeUserscript,
        revision: 4,
        content: "return 0;\n",
        isBuiltin: true,
      })
    );
    mocks.getUserscriptRevisions.mockResolvedValue(
      envelope([
        {
          revision: 2,
          isPinned: false,
          isActive: true,
          sizeBytes: 10,
          createdAtUtc: "2026-12-20T12:00:00Z",
        },
      ])
    );
    mocks.getUserscriptRevision.mockResolvedValue(envelope(activeUserscript));
    mocks.restoreUserscriptRevision.mockResolvedValue(
      envelope({ ...activeUserscript, revision: 5 })
    );
    mocks.setUserscriptRevisionPinned.mockResolvedValue(
      envelope({
        revision: 2,
        isPinned: true,
        isActive: true,
        sizeBytes: 10,
        createdAtUtc: "2026-12-20T12:00:00Z",
      })
    );
    mocks.getLogs.mockResolvedValue(envelope([]));
    mocks.getUserscriptLoader.mockResolvedValue(
      "// ==UserScript==\n// loader\n"
    );
    mocks.requestUserscriptSync.mockResolvedValue({
      success: true,
      errorMessage: undefined,
      statusCode: 200,
    });
    mocks.pingUserscript.mockResolvedValue({
      success: true,
      errorMessage: undefined,
      statusCode: 200,
    });
  });

  afterEach(() => {
    localStorage.clear();
    useServiceApiKeyModal.setState({ isOpen: false });
  });

  it("загружает и показывает состояние обоих провайдеров", async () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Cookies медиа", level: 1 })
    ).toBeTruthy();

    await openProviders();

    expect(mocks.getStatus).toHaveBeenCalledTimes(1);

    const youtube = cardOf("youtube");
    expect(within(youtube).getByText("Управляемые cookies MARS")).toBeTruthy();
    expect(await within(youtube).findByText("Работает")).toBeTruthy();
    expect(within(youtube).queryByText("Активны")).toBeNull();
    expect(within(youtube).getByText("12")).toBeTruthy();
    expect(within(youtube).getByText("Пробных треков")).toBeTruthy();
    expect(within(youtube).getByText("2")).toBeTruthy();
    expect(within(youtube).getByText("youtube.com, google.com")).toBeTruthy();
    expect(within(youtube).getByText("Пройдена")).toBeTruthy();
    expect(
      within(youtube).getByText("Последняя проверка сохранённых cookies")
    ).toBeTruthy();
    expect(
      within(youtube).getByText(
        /Сообщение проверки: Cookies проверены через yt-dlp\./
      )
    ).toBeTruthy();
    expect(
      youtube.querySelector('time[datetime="2026-12-20T10:00:00Z"]')
    ).not.toBeNull();
    expect(
      youtube.querySelector('time[datetime="2026-12-20T10:05:00Z"]')
    ).not.toBeNull();
    expect(within(youtube).getByText("настроен")).toBeTruthy();
    // Загрузка недоступна, пока файл не выбран; подсказка рядом объясняет это.
    expect(
      within(youtube).getByRole("button", {
        name: "Заменить cookies YouTube",
      })
    ).toBeDisabled();

    const yandex = cardOf("yandex-music");
    expect(
      within(yandex).getAllByText("Резервный файл окружения").length
    ).toBeTruthy();
    expect(within(yandex).getByText("Резервный файл")).toBeTruthy();
    expect(within(yandex).queryByText("Активны")).toBeNull();
    expect(within(yandex).getByText("Не выполнялась")).toBeTruthy();
    expect(
      within(yandex)
        .getByText("Пробных треков")
        .closest("div")
        ?.querySelector("dd")
    ).toHaveTextContent("0");
    expect(within(yandex).getAllByText("—").length).toBeGreaterThanOrEqual(3);
    expect(
      within(yandex).getByRole("button", {
        name: "Загрузить cookies Яндекс.Музыка",
      })
    ).toBeTruthy();
    expect(
      within(yandex).getByRole("button", {
        name: "Удалить cookies Яндекс.Музыка",
      })
    ).toBeDisabled();
    expect(
      within(yandex).getByRole("button", {
        name: "Проверить cookies Яндекс.Музыка",
      })
    ).not.toBeDisabled();
  });

  it("показывает недоступность хранилища и блокирует действия", async () => {
    mocks.getStatus.mockResolvedValue(
      envelope(
        statusDto({
          databaseAvailable: false,
          databaseMessage: "БД cookies недоступна",
        })
      )
    );

    renderPage();
    await openProviders();

    expect(
      screen.getByText("Хранилище управляемых cookies недоступно")
    ).toBeTruthy();
    expect(screen.getByText("БД cookies недоступна")).toBeTruthy();

    const youtube = cardOf("youtube");
    expect(
      within(youtube).getByLabelText("Файл Netscape cookies.txt")
    ).toBeDisabled();
    expect(
      within(youtube).getByRole("button", {
        name: "Заменить cookies YouTube",
      })
    ).toBeDisabled();
    expect(
      within(cardOf("yandex-music")).getByRole("button", {
        name: "Загрузить cookies Яндекс.Музыка",
      })
    ).toBeDisabled();
    expect(
      within(youtube).getByRole("button", {
        name: "Проверить cookies YouTube",
      })
    ).toBeDisabled();
    expect(
      within(youtube).getByRole("button", {
        name: "Удалить cookies YouTube",
      })
    ).toBeDisabled();
    expect(within(youtube).getByText(/Действия недоступны/)).toBeTruthy();
  });

  it("показывает ошибку начальной загрузки и повторяет запрос по кнопке", async () => {
    mocks.getStatus.mockRejectedValueOnce(new Error("Сеть недоступна"));

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить состояние cookies")
    ).toBeTruthy();
    expect(screen.getByText("Сеть недоступна")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    await openProviders();
    expect(mocks.getStatus).toHaveBeenCalledTimes(2);
  });

  it("показывает явную подсказку про ключ на 401 и открывает модалку", async () => {
    mocks.getStatus.mockRejectedValueOnce(
      new MediaCookiesHttpError(
        "Сервис требует ключ доступа (HTTP 401). Укажите X-Api-Key в шапке и повторите.",
        401
      )
    );

    renderPage();

    expect(await screen.findByText("Нужен ключ доступа")).toBeTruthy();
    expect(
      screen.getByText(
        "Сервис требует ключ доступа (HTTP 401). Укажите X-Api-Key в шапке и повторите."
      )
    ).toBeTruthy();
    expect(useServiceApiKeyModal.getState().isOpen).toBe(false);

    fireEvent.click(screen.getByRole("button", { name: "Указать ключ" }));

    expect(useServiceApiKeyModal.getState().isOpen).toBe(true);
  });

  it("показывает кнопку ключа при 401 во время обновления состояния", async () => {
    renderPage();
    await openProviders();

    mocks.getStatus.mockRejectedValueOnce(
      new MediaCookiesHttpError(
        "Сервис требует ключ доступа (HTTP 401). Укажите X-Api-Key в шапке и повторите.",
        401
      )
    );

    fireEvent.click(
      screen.getByRole("button", { name: "Обновить состояние cookies" })
    );

    expect(
      await screen.findByText("Не удалось обновить состояние cookies")
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Указать ключ" })).toBeTruthy();
  });

  it("перезагружает состояние и секции после сохранения ключа", async () => {
    mocks.getStatus
      .mockRejectedValueOnce(
        new MediaCookiesHttpError(
          "Сервис требует ключ доступа (HTTP 401). Укажите X-Api-Key в шапке и повторите.",
          401
        )
      )
      .mockResolvedValue(envelope(statusDto()));

    renderPage();

    expect(await screen.findByText("Нужен ключ доступа")).toBeTruthy();
    expect(mocks.getStatus).toHaveBeenCalledTimes(1);
    const userscriptCalls = mocks.getUserscript.mock.calls.length;
    const logsCalls = mocks.getLogs.mock.calls.length;

    act(() => {
      setServiceApiKey("test-service-key");
    });

    await openProviders();
    expect(mocks.getStatus).toHaveBeenCalledTimes(2);
    await waitFor(() => {
      expect(mocks.getUserscript.mock.calls.length).toBeGreaterThan(
        userscriptCalls
      );
      expect(mocks.getLogs.mock.calls.length).toBeGreaterThan(logsCalls);
    });
  });

  it("показывает пустое состояние, если сервис не вернул провайдеров", async () => {
    mocks.getStatus.mockResolvedValue(envelope(statusDto({ providers: [] })));

    renderPage();

    expect(
      await screen.findByText("Сервис не вернул данные о провайдерах cookies.")
    ).toBeTruthy();
  });

  it("загружает файл: показывает имя и размер, вызывает API и применяет новый статус", async () => {
    const updatedStatus = statusDto({
      providers: [
        youtubeStatus({
          cookieCount: 7,
          probeTargetCount: 3,
          domains: ["youtube.com"],
          updatedAt: "2026-12-20T11:00:00Z",
        }),
        yandexStatus(),
      ],
    });

    mocks.upload.mockResolvedValue(
      envelope(
        operationResult({
          status: updatedStatus,
          message: "Cookies проверены и сохранены.",
        })
      )
    );

    renderPage();
    await openProviders();

    const file = cookieFile();
    selectFile("youtube", file);

    const youtube = cardOf("youtube");
    expect(within(youtube).getByText(/Выбран файл:/)).toHaveTextContent(
      "cookies.txt"
    );

    const uploadButton = within(youtube).getByRole("button", {
      name: "Заменить cookies YouTube",
    });
    expect(uploadButton).not.toBeDisabled();

    fireEvent.click(uploadButton);

    await waitFor(() => {
      expect(mocks.upload).toHaveBeenCalledWith("youtube", file);
    });
    expect(await within(youtube).findByText("Cookies сохранены")).toBeTruthy();
    expect(await within(youtube).findByText("7")).toBeTruthy();
    expect(await within(youtube).findByText("3")).toBeTruthy();
    expect(within(youtube).queryByText(/Выбран файл:/)).toBeNull();
  });

  it("показывает прогресс и блокирует действия, пока загрузка идёт", async () => {
    const pending = deferred<ReturnType<typeof envelope>>();

    mocks.upload.mockReturnValue(pending.promise);

    renderPage();
    await openProviders();

    const youtube = cardOf("youtube");
    selectFile("youtube", cookieFile());
    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Заменить cookies YouTube",
      })
    );

    expect(
      within(youtube).getByRole("button", {
        name: "Заменить cookies YouTube",
      })
    ).toBeDisabled();
    expect(
      within(youtube).getByRole("button", {
        name: "Удалить cookies YouTube",
      })
    ).toBeDisabled();
    expect(youtube.getAttribute("aria-busy")).toBe("true");

    await act(async () => {
      pending.resolve(envelope(operationResult()));
    });

    expect(await within(youtube).findByText("Cookies сохранены")).toBeTruthy();
    expect(youtube.getAttribute("aria-busy")).toBe("false");
  });

  it.each([
    {
      outcome: "invalid",
      title: "Файл не принят",
      message: "Строка 2: ожидается 7 полей Netscape cookie.",
      expected: /Строка 2: ожидается 7 полей Netscape cookie\./,
    },
    {
      outcome: "rejected",
      title: "Cookies отклонены живой проверкой",
      message: "Проверка cookies отклонена.",
      expected: /Cookies не сохранены\./,
    },
    {
      outcome: "verification-unavailable",
      title: "Проверка недоступна — cookies не сохранены",
      message: "yt-dlp недоступен; проверка cookies не выполнена.",
      expected: /не означает, что cookies недействительны/,
    },
    {
      outcome: "storage-unavailable",
      title: "Хранилище недоступно",
      message: "Хранилище управляемых cookies недоступно.",
      expected: /Хранилище управляемых cookies недоступно\./,
    },
  ])(
    "различает результат загрузки $outcome",
    async ({ outcome, title, message, expected }) => {
      mocks.upload.mockResolvedValue(
        failureEnvelope(
          operationResult({
            succeeded: false,
            outcome,
            message,
          })
        )
      );

      renderPage();
      await openProviders();

      const youtube = cardOf("youtube");
      selectFile("youtube", cookieFile());
      fireEvent.click(
        within(youtube).getByRole("button", {
          name: "Заменить cookies YouTube",
        })
      );

      expect(await within(youtube).findByText(title)).toBeTruthy();
      expect(within(youtube).getByText(expected)).toBeTruthy();
    }
  );

  it("не смешивает rejected и verification-unavailable", async () => {
    mocks.upload
      .mockResolvedValueOnce(
        failureEnvelope(
          operationResult({
            succeeded: false,
            outcome: "rejected",
            message: "Cookies недействительны.",
          })
        )
      )
      .mockResolvedValueOnce(
        failureEnvelope(
          operationResult({
            succeeded: false,
            outcome: "verification-unavailable",
            message: "Нет сети для проверки.",
          })
        )
      );

    renderPage();
    await openProviders();
    const youtube = cardOf("youtube");
    const uploadButton = () =>
      within(youtube).getByRole("button", {
        name: "Заменить cookies YouTube",
      });

    selectFile("youtube", cookieFile());
    fireEvent.click(uploadButton());
    expect(
      await within(youtube).findByText("Cookies отклонены живой проверкой")
    ).toBeTruthy();
    expect(
      within(youtube).queryByText(/не означает, что cookies недействительны/)
    ).toBeNull();

    selectFile("youtube", cookieFile());
    fireEvent.click(uploadButton());
    expect(
      await within(youtube).findByText(
        "Проверка недоступна — cookies не сохранены"
      )
    ).toBeTruthy();
    expect(
      within(youtube).getByText(/не означает, что cookies недействительны/)
    ).toBeTruthy();
  });

  it("проверяет размер файла до отправки и не вызывает API", async () => {
    renderPage();
    await openProviders();

    const bigFile = cookieFile("x".repeat(256 * 1024 + 1), "big-cookies.txt");

    selectFile("youtube", bigFile);

    const youtube = cardOf("youtube");
    expect(within(youtube).getByText(/больше 256 КБ/)).toBeTruthy();
    const uploadButton = within(youtube).getByRole("button", {
      name: "Заменить cookies YouTube",
    });
    expect(uploadButton).toBeDisabled();

    fireEvent.click(uploadButton);
    expect(mocks.upload).not.toHaveBeenCalled();
  });

  it("удаляет cookies только после подтверждения; отмена ничего не делает", async () => {
    renderPage();
    await openProviders();

    const youtube = cardOf("youtube");

    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Удалить cookies YouTube",
      })
    );

    const dialog = await screen.findByRole("dialog");
    expect(
      within(dialog).getByText(/Будут удалены только cookies/)
    ).toBeTruthy();
    expect(within(dialog).getByText(/резервный файл окружения/)).toBeTruthy();

    fireEvent.click(within(dialog).getByRole("button", { name: "Отмена" }));

    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
    expect(mocks.remove).not.toHaveBeenCalled();

    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Удалить cookies YouTube",
      })
    );
    const confirmDialog = await screen.findByRole("dialog");
    fireEvent.click(
      within(confirmDialog).getByRole("button", { name: "Удалить cookies" })
    );

    await waitFor(() => {
      expect(mocks.remove).toHaveBeenCalledWith("youtube");
    });
    expect(await within(youtube).findByText("Cookies удалены")).toBeTruthy();
    expect(
      within(youtube).getAllByText("Резервный файл окружения").length
    ).toBeTruthy();
  });

  it("показывает ошибку удаления и закрывает подтверждение", async () => {
    mocks.remove.mockResolvedValue(
      failureEnvelope(
        operationResult({
          succeeded: false,
          outcome: "storage-unavailable",
          message: "Хранилище управляемых cookies недоступно.",
        })
      )
    );

    renderPage();
    await openProviders();
    const youtube = cardOf("youtube");

    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Удалить cookies YouTube",
      })
    );
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(
      within(dialog).getByRole("button", { name: "Удалить cookies" })
    );

    expect(
      await within(youtube).findByText("Хранилище недоступно")
    ).toBeTruthy();
    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
  });

  it("перепроверяет cookies и предупреждает, что активные cookies не отключаются", async () => {
    mocks.verify.mockResolvedValue(
      failureEnvelope(
        operationResult({
          succeeded: false,
          outcome: "rejected",
          message: "Проверка cookies отклонена.",
          status: statusDto({
            providers: [
              youtubeStatus({
                active: true,
                verificationStatus: "rejected",
                verificationMessage:
                  "Проверка cookies отклонена: yt-dlp сообщил об ошибке.",
              }),
              yandexStatus(),
            ],
          }),
        })
      )
    );

    renderPage();
    await openProviders();
    const youtube = cardOf("youtube");

    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Проверить cookies YouTube",
      })
    );

    await waitFor(() => {
      expect(mocks.verify).toHaveBeenCalledWith("youtube");
    });
    expect(
      await within(youtube).findByText("Проверка отклонила cookies")
    ).toBeTruthy();
    expect(
      within(youtube).getByText(
        /Активные cookies не отключены и не удалены автоматически\./
      )
    ).toBeTruthy();
    expect(within(youtube).queryByText("Активны")).toBeNull();
    expect(within(youtube).getByText("Отклонена")).toBeTruthy();
  });

  it("показывает успешную перепроверку и недоступность проверки", async () => {
    mocks.verify
      .mockResolvedValueOnce(
        envelope(
          operationResult({
            outcome: "verified",
            message: "Cookies проверены через yt-dlp.",
          })
        )
      )
      .mockResolvedValueOnce(
        failureEnvelope(
          operationResult({
            succeeded: false,
            outcome: "verification-unavailable",
            message: "Проверка cookies не завершилась за отведённое время.",
          })
        )
      );

    renderPage();
    await openProviders();
    const youtube = cardOf("youtube");
    const verifyButton = within(youtube).getByRole("button", {
      name: "Проверить cookies YouTube",
    });

    fireEvent.click(verifyButton);
    expect(await within(youtube).findByText("Cookies проверены")).toBeTruthy();

    fireEvent.click(verifyButton);
    expect(
      await within(youtube).findByText("Проверка недоступна")
    ).toBeTruthy();
    expect(
      within(youtube).getByText(/Активные cookies не изменены\./)
    ).toBeTruthy();
  });

  it("показывает состояние загрузки кнопки перепроверки", async () => {
    const pending = deferred<ReturnType<typeof envelope>>();

    mocks.verify.mockReturnValue(pending.promise);

    renderPage();
    await openProviders();
    const youtube = cardOf("youtube");
    const verifyButton = within(youtube).getByRole("button", {
      name: "Проверить cookies YouTube",
    });

    fireEvent.click(verifyButton);
    expect(verifyButton).toBeDisabled();

    await act(async () => {
      pending.resolve(envelope(operationResult({ outcome: "verified" })));
    });

    expect(await within(youtube).findByText("Cookies проверены")).toBeTruthy();
  });

  it("показывает блоки userscript, истории и логов вместо скрипта для консоли", async () => {
    renderPage();
    await waitForCards();

    expect(screen.queryByText("Скрипт для консоли браузера")).toBeNull();
    expect(
      screen.getByRole("heading", {
        name: "Userscript сбора cookies",
        level: 2,
      })
    ).toBeTruthy();

    openTab("script");
    expect(
      screen.getByRole("heading", {
        name: "Редактируемое тело userscript",
        level: 2,
      })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "История ревизий", level: 2 })
    ).toBeTruthy();
    expect(await screen.findByLabelText("Код userscript")).toHaveValue(
      "return 1;\n"
    );
    expect(await screen.findByTestId("media-cookie-revision-2")).toBeTruthy();

    openTab("logs");
    expect(
      screen.getByRole("heading", { name: "Логи cookies", level: 2 })
    ).toBeTruthy();
    expect(await screen.findByText("Логов cookies пока нет.")).toBeTruthy();
  });

  it("показывает сетевую ошибку операции и не оставляет пустой отклик", async () => {
    mocks.upload.mockRejectedValue(new Error("Сервис недоступен"));

    renderPage();
    await openProviders();
    const youtube = cardOf("youtube");
    selectFile("youtube", cookieFile());
    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Заменить cookies YouTube",
      })
    );

    expect(
      await within(youtube).findByText("Операция не выполнена")
    ).toBeTruthy();
    expect(within(youtube).getByText("Сервис недоступен")).toBeTruthy();
  });

  it("показывает панель состояния связки, этапы и бейдж вердикта в карточке", async () => {
    renderPage();
    await openProviders();
    await screen.findByText("Cookies YouTube работают.");

    const youtube = cardOf("youtube");
    expect(within(youtube).getByText("Работает")).toBeTruthy();
    expect(within(youtube).queryByText("Активны")).toBeNull();
    expect(
      within(youtube).getByText("Последняя проверка сохранённых cookies")
    ).toBeTruthy();
    expect(within(youtube).getByText("Пройдена")).toBeTruthy();

    expect(
      within(cardOf("yandex-music")).getByText("Резервный файл")
    ).toBeTruthy();

    openTab("diagnostics");
    const panel = screen.getByRole("region", { name: "Состояние связки" });
    expect(within(panel).getByText("Работает")).toBeTruthy();
    expect(within(panel).getByText("Действий не требуется.")).toBeTruthy();
    expect(
      within(panel).getByTestId("media-cookie-health-stages")
    ).toBeTruthy();
  });

  it("показывает загрузку вердикта в карточке до ответа health", async () => {
    const pendingHealth = deferred<ReturnType<typeof envelope>>();

    mocks.getHealth.mockReturnValueOnce(pendingHealth.promise);

    renderPage();
    await openProviders();

    const youtube = cardOf("youtube");
    expect(within(youtube).getByText("Состояние загружается")).toBeTruthy();
    openTab("diagnostics");
    expect(screen.getByText("Загрузка состояния связки...")).toBeTruthy();

    await act(async () => {
      pendingHealth.resolve(envelope(healthDto()));
    });

    expect(await screen.findByText("Cookies YouTube работают.")).toBeTruthy();
    openTab("cookies");
    expect(await within(youtube).findByText("Работает")).toBeTruthy();
  });

  it("ошибка health не ломает карточки и панель предлагает повторить", async () => {
    mocks.getHealth.mockRejectedValueOnce(new Error("Health недоступен"));

    renderPage();
    await openProviders();

    const youtube = cardOf("youtube");
    expect(within(youtube).getByText("Состояние неизвестно")).toBeTruthy();
    expect(
      within(youtube).getByRole("button", {
        name: "Проверить cookies YouTube",
      })
    ).not.toBeDisabled();

    openTab("diagnostics");
    expect(
      await screen.findByText("Не удалось загрузить состояние связки")
    ).toBeTruthy();
    expect(screen.getByText("Health недоступен")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    await waitFor(() => {
      expect(mocks.getHealth).toHaveBeenCalledTimes(2);
    });
    expect(await screen.findByText("Cookies YouTube работают.")).toBeTruthy();
    openTab("cookies");
    expect(await within(youtube).findByText("Работает")).toBeTruthy();
  });

  it("обновляет состояние связки после операции и по кнопке «Обновить»", async () => {
    renderPage();
    await openProviders();
    await screen.findByText("Cookies YouTube работают.");

    expect(mocks.getHealth).toHaveBeenCalledTimes(1);

    const youtube = cardOf("youtube");
    selectFile("youtube", cookieFile());
    fireEvent.click(
      within(youtube).getByRole("button", {
        name: "Заменить cookies YouTube",
      })
    );

    expect(await within(youtube).findByText("Cookies сохранены")).toBeTruthy();

    await waitFor(() => {
      expect(mocks.getHealth).toHaveBeenCalledTimes(2);
    });

    fireEvent.click(
      screen.getByRole("button", { name: "Обновить состояние cookies" })
    );

    await waitFor(() => {
      expect(mocks.getHealth).toHaveBeenCalledTimes(3);
      expect(mocks.getStatus).toHaveBeenCalledTimes(2);
    });
  });

  it("по умолчанию открывает вкладку Userscript и переключает панели", async () => {
    renderPage();
    await waitForCards();

    const userscriptTab = screen.getByTestId("media-cookies-tab-userscript");
    expect(userscriptTab).toHaveAttribute("aria-selected", "true");
    expect(
      screen.getByTestId("media-cookies-panel-userscript")
    ).not.toHaveAttribute("hidden");
    expect(screen.getByTestId("media-cookie-userscript-panel")).toBeTruthy();
    expect(screen.getByTestId("media-cookie-userscript-loader")).toBeTruthy();
    expect(screen.getByTestId("media-cookies-panel-cookies")).toHaveAttribute(
      "hidden"
    );

    openTab("cookies");
    expect(screen.getByTestId("media-cookies-tab-cookies")).toHaveAttribute(
      "aria-selected",
      "true"
    );
    expect(userscriptTab).toHaveAttribute("aria-selected", "false");
    expect(
      screen.getByTestId("media-cookies-panel-cookies")
    ).not.toHaveAttribute("hidden");
    expect(
      screen.getByTestId("media-cookies-panel-userscript")
    ).toHaveAttribute("hidden");
    expect(
      within(cardOf("youtube")).getByRole("button", {
        name: "Заменить cookies YouTube",
      })
    ).toBeTruthy();

    openTab("diagnostics");
    expect(
      screen.getByRole("region", { name: "Состояние связки" })
    ).toBeTruthy();

    openTab("script");
    expect(
      screen.getByRole("heading", {
        name: "Редактируемое тело userscript",
        level: 2,
      })
    ).toBeTruthy();
    expect(screen.getByTestId("media-cookies-panel-script")).toBeTruthy();
    expect(
      within(screen.getByTestId("media-cookies-panel-script")).queryByTestId(
        "media-cookie-userscript-loader"
      )
    ).toBeNull();
    expect(await screen.findByLabelText("Код userscript")).toHaveValue(
      "return 1;\n"
    );

    openTab("logs");
    expect(
      screen.getByRole("heading", { name: "Логи cookies", level: 2 })
    ).toBeTruthy();
    expect(await screen.findByText("Логов cookies пока нет.")).toBeTruthy();
  });

  it("переключает вкладки клавиатурой и не сбрасывает их при обновлении", async () => {
    renderPage();
    await waitForCards();

    const userscriptTab = screen.getByTestId("media-cookies-tab-userscript");
    userscriptTab.focus();
    fireEvent.keyDown(userscriptTab, { key: "ArrowRight" });

    const cookiesTab = screen.getByTestId("media-cookies-tab-cookies");
    expect(cookiesTab).toHaveAttribute("aria-selected", "true");
    expect(document.activeElement).toBe(cookiesTab);

    fireEvent.keyDown(cookiesTab, { key: "End" });
    const logsTab = screen.getByTestId("media-cookies-tab-logs");
    expect(logsTab).toHaveAttribute("aria-selected", "true");

    fireEvent.keyDown(logsTab, { key: "Home" });
    expect(userscriptTab).toHaveAttribute("aria-selected", "true");

    fireEvent.keyDown(userscriptTab, { key: "ArrowLeft" });
    expect(logsTab).toHaveAttribute("aria-selected", "true");

    openTab("cookies");
    expect(cookiesTab).toHaveAttribute("aria-selected", "true");

    fireEvent.click(
      screen.getByRole("button", { name: "Обновить состояние cookies" })
    );

    await waitFor(() => {
      expect(mocks.getStatus).toHaveBeenCalledTimes(2);
    });
    expect(cookiesTab).toHaveAttribute("aria-selected", "true");
    expect(
      screen.getByTestId("media-cookies-panel-cookies")
    ).not.toHaveAttribute("hidden");
  });

  it("оставляет установку userscript на вкладке Userscript без данных health", async () => {
    mocks.getHealth.mockRejectedValueOnce(new Error("Health недоступен"));

    renderPage();
    await waitForCards();
    await screen.findByText("Не удалось загрузить состояние userscript");

    expect(
      screen.getByTestId("media-cookies-panel-userscript")
    ).not.toHaveAttribute("hidden");
    expect(
      screen.getByTestId("media-cookie-userscript-installation")
    ).toBeTruthy();
    expect(screen.getByTestId("media-cookie-userscript-loader")).toBeTruthy();
  });
});
