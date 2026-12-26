import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type {
  CookieEventDto,
  CookieUserscriptDocumentDto,
  CookieUserscriptRevisionDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { MAX_USERSCRIPT_BYTES } from "../userscriptUi";
import MediaCookieUserscriptSection from "./MediaCookieUserscriptSection";

vi.mock("./MediaCookieCodeEditor", () => ({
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

const envelope = <T,>(result: T) => ({
  success: true,
  result,
  errorMessage: undefined as string | undefined,
  statusCode: 200,
});

const failure = (errorMessage: string, result?: unknown) => ({
  success: false,
  result,
  errorMessage,
  statusCode: 400,
});

const deferred = <T,>() => Promise.withResolvers<T>();

const activeDocument = (
  overrides: Partial<CookieUserscriptDocumentDto> = {}
): CookieUserscriptDocumentDto => ({
  revision: 2,
  content: "return 1;\n",
  isBuiltin: false,
  isPinned: false,
  updatedAtUtc: "2026-12-20T12:00:00Z",
  sizeBytes: 10,
  ...overrides,
});

const revision = (
  overrides: Partial<CookieUserscriptRevisionDto> = {}
): CookieUserscriptRevisionDto => ({
  revision: 2,
  isPinned: false,
  isActive: true,
  sizeBytes: 10,
  createdAtUtc: "2026-12-20T12:00:00Z",
  ...overrides,
});

const logEntry = (overrides: Partial<CookieEventDto> = {}): CookieEventDto => ({
  id: 1,
  occurredAtUtc: "2026-12-20T12:00:00Z",
  provider: "youtube",
  source: "userscript",
  action: "sync",
  outcome: "saved",
  level: "info",
  message: "Cookies сохранены.",
  durationMs: 120,
  revision: 2,
  ...overrides,
});

const createApi = () => {
  const apiMocks = {
    getUserscript: vi.fn().mockResolvedValue(envelope(activeDocument())),
    saveUserscript: vi
      .fn()
      .mockResolvedValue(
        envelope(activeDocument({ revision: 3, content: "return 2;\n" }))
      ),
    resetUserscript: vi.fn().mockResolvedValue(
      envelope(
        activeDocument({
          revision: 4,
          content: "return 0;\n",
          isBuiltin: true,
        })
      )
    ),
    getUserscriptRevisions: vi.fn().mockResolvedValue(envelope([revision()])),
    getUserscriptRevision: vi
      .fn()
      .mockResolvedValue(
        envelope(activeDocument({ revision: 3, content: "return 3;\n" }))
      ),
    restoreUserscriptRevision: vi
      .fn()
      .mockResolvedValue(
        envelope(activeDocument({ revision: 5, content: "return 5;\n" }))
      ),
    setUserscriptRevisionPinned: vi
      .fn()
      .mockResolvedValue(envelope(revision({ isPinned: true }))),
    getLogs: vi.fn().mockResolvedValue(envelope([] as CookieEventDto[])),
  };

  return { apiMocks, api: apiMocks as unknown as YouTubeCookiesApi };
};

const editorCard = () => screen.getByTestId("media-cookie-userscript-editor");
const historyCard = () => screen.getByTestId("media-cookie-userscript-history");
const codeEditor = () =>
  screen.getByLabelText("Код userscript") as HTMLTextAreaElement;

const renderLoaded = async (api: YouTubeCookiesApi) => {
  const view = renderWithProviders(<MediaCookieUserscriptSection api={api} />);

  await screen.findByLabelText("Код userscript");

  return view;
};

describe("MediaCookieUserscriptSection", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("загружает активное тело, метаданные и параметры контекста", async () => {
    const { api, apiMocks } = createApi();

    await renderLoaded(api);
    await screen.findByTestId("media-cookie-revision-2");

    expect(screen.queryByTestId("media-cookie-userscript-loader")).toBeNull();
    expect(apiMocks.getUserscript).toHaveBeenCalledTimes(1);
    expect(codeEditor()).toHaveValue("return 1;\n");
    expect(within(editorCard()).getByText("Ревизия 2")).toBeTruthy();
    expect(within(editorCard()).getByText(/Сохранённая версия/)).toBeTruthy();
    expect(within(editorCard()).getByText(/Обновлено:/)).toBeTruthy();
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-dirty")
    ).toHaveTextContent("Изменений нет");
    expect(
      within(editorCard()).getByRole("button", { name: "Сохранить" })
    ).toBeDisabled();
    expect(
      within(editorCard()).getByRole("button", { name: "Отменить изменения" })
    ).toBeDisabled();

    for (const parameter of [
      "GM_cookie",
      "GM_xmlhttpRequest",
      "GM_getValue",
      "GM_setValue",
      "GM_notification",
      "GM_registerMenuCommand",
      "baseUrl",
      "loaderVersion",
      "scriptRevision",
      "provider",
      "hostname",
      "providerRoots",
      "reportClientLog",
    ]) {
      expect(within(editorCard()).getByText(parameter)).toBeTruthy();
    }
    expect(within(editorCard()).getByText(/правами/)).toBeTruthy();
    expect(within(editorCard()).getByText(/131072/)).toBeTruthy();
  });

  it("показывает загрузку, ошибку загрузки и повторяет запрос", async () => {
    const { api, apiMocks } = createApi();
    const pending = deferred<ReturnType<typeof envelope>>();

    apiMocks.getUserscript.mockReturnValueOnce(pending.promise);

    renderWithProviders(<MediaCookieUserscriptSection api={api} />);

    expect(await screen.findByText("Загрузка тела userscript...")).toBeTruthy();

    pending.resolve(failure("Сервис недоступен"));

    expect(
      await screen.findByText("Не удалось загрузить userscript")
    ).toBeTruthy();
    expect(screen.getByText("Сервис недоступен")).toBeTruthy();

    fireEvent.click(
      within(editorCard()).getByRole("button", { name: "Повторить" })
    );

    expect(await screen.findByLabelText("Код userscript")).toHaveValue(
      "return 1;\n"
    );
    expect(apiMocks.getUserscript).toHaveBeenCalledTimes(2);
  });

  it("редактирует черновик, сохраняет с индикатором загрузки и обновляет историю", async () => {
    const { api, apiMocks } = createApi();
    const pending = deferred<ReturnType<typeof envelope>>();

    apiMocks.saveUserscript.mockReturnValueOnce(pending.promise);

    await renderLoaded(api);
    await screen.findByTestId("media-cookie-revision-2");

    fireEvent.change(codeEditor(), { target: { value: "return 2;\n" } });

    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-dirty")
    ).toHaveTextContent("Есть несохранённые изменения");
    expect(
      within(editorCard()).getByText(/Символов: 10 · Байт: 10/)
    ).toBeTruthy();

    const saveButton = within(editorCard()).getByRole("button", {
      name: "Сохранить",
    });
    expect(saveButton).not.toBeDisabled();

    fireEvent.click(saveButton);

    expect(apiMocks.saveUserscript).toHaveBeenCalledWith("return 2;\n");
    expect(saveButton).toBeDisabled();
    expect(editorCard().getAttribute("aria-busy")).toBe("true");

    pending.resolve(
      envelope(activeDocument({ revision: 3, content: "return 2;\n" }))
    );

    expect(
      await within(editorCard()).findByText("Userscript сохранён")
    ).toBeTruthy();
    expect(
      within(editorCard()).getByText(
        "Создана ревизия 3. Обновите userscript в Tampermonkey/Violentmonkey, чтобы применить изменения."
      )
    ).toBeTruthy();
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-dirty")
    ).toHaveTextContent("Изменений нет");
    await waitFor(() => {
      expect(apiMocks.getUserscriptRevisions).toHaveBeenCalledTimes(2);
    });
  });

  it("отменяет изменения к серверному содержимому", async () => {
    const { api } = createApi();

    await renderLoaded(api);
    fireEvent.change(codeEditor(), { target: { value: "return 99;\n" } });

    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-dirty")
    ).toHaveTextContent("Есть несохранённые изменения");

    fireEvent.click(
      within(editorCard()).getByRole("button", { name: "Отменить изменения" })
    );

    expect(codeEditor()).toHaveValue("return 1;\n");
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-dirty")
    ).toHaveTextContent("Изменений нет");
  });

  it("отклоняет пустой код, синтаксическую ошибку и превышение размера", async () => {
    const { api } = createApi();

    await renderLoaded(api);

    fireEvent.change(codeEditor(), { target: { value: " ".repeat(3) } });
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-validation")
    ).toHaveTextContent("Код userscript не может быть пустым.");
    expect(
      within(editorCard()).getByRole("button", { name: "Сохранить" })
    ).toBeDisabled();

    fireEvent.change(codeEditor(), { target: { value: "const x = ;" } });
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-validation")
    ).toHaveTextContent("Синтаксическая ошибка");
    expect(
      within(editorCard()).getByRole("button", { name: "Сохранить" })
    ).toBeDisabled();

    fireEvent.change(codeEditor(), {
      target: { value: "a".repeat(MAX_USERSCRIPT_BYTES + 1) },
    });
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-validation")
    ).toHaveTextContent(`превышает предел ${MAX_USERSCRIPT_BYTES} байт`);
    expect(
      within(editorCard()).getByRole("button", { name: "Сохранить" })
    ).toBeDisabled();
  });

  it("показывает ошибку сохранения и оставляет черновик", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.saveUserscript.mockRejectedValueOnce(new Error("Сеть недоступна"));

    await renderLoaded(api);
    fireEvent.change(codeEditor(), { target: { value: "return 2;\n" } });
    fireEvent.click(
      within(editorCard()).getByRole("button", { name: "Сохранить" })
    );

    expect(
      await within(editorCard()).findByText("Не удалось сохранить userscript")
    ).toBeTruthy();
    expect(within(editorCard()).getByText("Сеть недоступна")).toBeTruthy();
    expect(codeEditor()).toHaveValue("return 2;\n");
  });

  it("сбрасывает к встроенному только после подтверждения", async () => {
    const { api, apiMocks } = createApi();

    await renderLoaded(api);
    await screen.findByTestId("media-cookie-revision-2");

    fireEvent.change(codeEditor(), { target: { value: "return 99;\n" } });
    fireEvent.click(
      within(editorCard()).getByRole("button", {
        name: "Сбросить к встроенному",
      })
    );

    let dialog = await screen.findByRole("dialog");
    expect(
      within(dialog).getByText("Сбросить userscript к встроенному?")
    ).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Отмена" }));

    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
    expect(apiMocks.resetUserscript).not.toHaveBeenCalled();

    fireEvent.click(
      within(editorCard()).getByRole("button", {
        name: "Сбросить к встроенному",
      })
    );
    dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Сбросить" }));

    await waitFor(() => {
      expect(apiMocks.resetUserscript).toHaveBeenCalledTimes(1);
    });
    expect(
      await within(editorCard()).findByText("Userscript сброшен к встроенному")
    ).toBeTruthy();
    expect(codeEditor()).toHaveValue("return 0;\n");
    expect(within(editorCard()).getByText("Встроенная")).toBeTruthy();
    await waitFor(() => {
      expect(apiMocks.getUserscriptRevisions).toHaveBeenCalledTimes(2);
    });
  });

  it("показывает ошибку сброса и закрывает подтверждение", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.resetUserscript.mockResolvedValueOnce(
      failure("Хранилище недоступно")
    );

    await renderLoaded(api);
    fireEvent.click(
      within(editorCard()).getByRole("button", {
        name: "Сбросить к встроенному",
      })
    );
    fireEvent.click(
      within(await screen.findByRole("dialog")).getByRole("button", {
        name: "Сбросить",
      })
    );

    expect(
      await within(editorCard()).findByText("Не удалось сбросить userscript")
    ).toBeTruthy();
    expect(within(editorCard()).getByText("Хранилище недоступно")).toBeTruthy();
    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
    expect(codeEditor()).toHaveValue("return 1;\n");
  });

  it("показывает загрузку, ошибку и пустую историю ревизий", async () => {
    const { api, apiMocks } = createApi();
    const pending = deferred<ReturnType<typeof envelope>>();

    apiMocks.getUserscriptRevisions
      .mockReturnValueOnce(pending.promise)
      .mockResolvedValueOnce(envelope([]));

    await renderLoaded(api);

    expect(
      await within(historyCard()).findByText("Загрузка истории ревизий...")
    ).toBeTruthy();

    pending.resolve(failure("История недоступна"));

    expect(
      await within(historyCard()).findByText(
        "Не удалось загрузить историю ревизий"
      )
    ).toBeTruthy();
    expect(within(historyCard()).getByText("История недоступна")).toBeTruthy();

    fireEvent.click(
      within(historyCard()).getByRole("button", { name: "Повторить" })
    );

    expect(
      await within(historyCard()).findByText("Сохранённых ревизий пока нет.")
    ).toBeTruthy();
  });

  it("показывает ревизии с бейджами и метаданными", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.getUserscriptRevisions.mockResolvedValue(
      envelope([
        revision({
          revision: 5,
          isPinned: true,
          isActive: false,
          sizeBytes: 2048,
        }),
        revision({
          revision: 4,
          isPinned: false,
          isActive: true,
          sizeBytes: 512,
        }),
      ])
    );

    await renderLoaded(api);

    const pinnedRow = await within(historyCard()).findByTestId(
      "media-cookie-revision-5"
    );
    expect(within(pinnedRow).getByText("Стабильная")).toBeTruthy();
    expect(within(pinnedRow).getByText("Ревизия 5")).toBeTruthy();
    expect(within(pinnedRow).getByText(/2 КБ/)).toBeTruthy();
    expect(
      within(pinnedRow).getByRole("button", {
        name: "Открепить ревизию 5",
      })
    ).toBeTruthy();

    const activeRow = within(historyCard()).getByTestId(
      "media-cookie-revision-4"
    );
    expect(within(activeRow).getByText("Текущая")).toBeTruthy();
    expect(
      within(activeRow).getByRole("button", {
        name: "Загрузить ревизию 4 в редактор",
      })
    ).toBeTruthy();
    expect(within(activeRow).getByText(/512 Б/)).toBeTruthy();
    expect(activeRow.querySelector("time")?.getAttribute("datetime")).toBe(
      "2026-12-20T12:00:00Z"
    );
  });

  it("просматривает ревизию в модальном окне только для чтения и повторяет при ошибке", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.getUserscriptRevision
      .mockResolvedValueOnce(failure("Содержимое недоступно"))
      .mockResolvedValueOnce(
        envelope(activeDocument({ revision: 3, content: "return 3;\n" }))
      );

    await renderLoaded(api);
    const row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );

    fireEvent.click(
      within(row).getByRole("button", { name: "Просмотреть ревизию 2" })
    );

    const dialog = await screen.findByRole("dialog");
    expect(
      await within(dialog).findByText("Не удалось загрузить ревизию 2")
    ).toBeTruthy();
    expect(within(dialog).getByText("Содержимое недоступно")).toBeTruthy();
    expect(apiMocks.getUserscriptRevision).toHaveBeenCalledWith(2);

    fireEvent.click(within(dialog).getByRole("button", { name: "Повторить" }));

    const viewer = (await within(dialog).findByLabelText(
      "Содержимое ревизии 2"
    )) as HTMLTextAreaElement;
    expect(viewer.value).toBe("return 3;\n");
    expect(viewer.readOnly).toBe(true);

    fireEvent.click(within(dialog).getByRole("button", { name: "Закрыть" }));
    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
  });

  it("загружает ревизию в редактор без сохранения и спрашивает при грязном черновике", async () => {
    const { api, apiMocks } = createApi();

    await renderLoaded(api);
    const row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );

    fireEvent.click(
      within(row).getByRole("button", {
        name: "Загрузить ревизию 2 в редактор",
      })
    );

    expect(
      await within(editorCard()).findByText("Ревизия загружена в редактор")
    ).toBeTruthy();
    expect(codeEditor()).toHaveValue("return 3;\n");
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-dirty")
    ).toHaveTextContent("Есть несохранённые изменения");
    expect(apiMocks.saveUserscript).not.toHaveBeenCalled();

    fireEvent.change(codeEditor(), { target: { value: "return 77;\n" } });
    apiMocks.getUserscriptRevision.mockResolvedValue(
      envelope(activeDocument({ revision: 1, content: "return 1;\n" }))
    );

    fireEvent.click(
      within(row).getByRole("button", {
        name: "Загрузить ревизию 2 в редактор",
      })
    );

    let dialog = await screen.findByRole("dialog");
    expect(
      within(dialog).getByText("Отменить несохранённые изменения?")
    ).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Отмена" }));

    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
    expect(codeEditor()).toHaveValue("return 77;\n");

    fireEvent.click(
      within(row).getByRole("button", {
        name: "Загрузить ревизию 2 в редактор",
      })
    );
    dialog = await screen.findByRole("dialog");
    fireEvent.click(
      within(dialog).getByRole("button", { name: "Загрузить ревизию" })
    );

    await waitFor(() => {
      expect(codeEditor()).toHaveValue("return 1;\n");
    });
    expect(apiMocks.saveUserscript).not.toHaveBeenCalled();
  });

  it("показывает ошибку загрузки ревизии в редактор", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.getUserscriptRevision.mockRejectedValueOnce(
      new Error("Сеть недоступна")
    );

    await renderLoaded(api);
    const row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );

    fireEvent.click(
      within(row).getByRole("button", {
        name: "Загрузить ревизию 2 в редактор",
      })
    );

    expect(
      await within(historyCard()).findByText("Не удалось загрузить ревизию")
    ).toBeTruthy();
    expect(within(historyCard()).getByText("Сеть недоступна")).toBeTruthy();
  });

  it("восстанавливает ревизию после подтверждения и обновляет редактор", async () => {
    const { api, apiMocks } = createApi();

    await renderLoaded(api);
    const row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );

    fireEvent.click(
      within(row).getByRole("button", { name: "Восстановить ревизию 2" })
    );

    let dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Восстановить ревизию 2?")).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Отмена" }));
    await waitFor(() => {
      expect(screen.queryByRole("dialog")).toBeNull();
    });
    expect(apiMocks.restoreUserscriptRevision).not.toHaveBeenCalled();

    fireEvent.click(
      within(row).getByRole("button", { name: "Восстановить ревизию 2" })
    );
    dialog = await screen.findByRole("dialog");
    fireEvent.click(
      within(dialog).getByRole("button", { name: "Восстановить" })
    );

    await waitFor(() => {
      expect(apiMocks.restoreUserscriptRevision).toHaveBeenCalledWith(2);
    });
    expect(
      await within(historyCard()).findByText("Ревизия восстановлена")
    ).toBeTruthy();
    expect(within(historyCard()).getByText(/создана ревизия 5/)).toBeTruthy();
    expect(codeEditor()).toHaveValue("return 5;\n");
    await waitFor(() => {
      expect(apiMocks.getUserscriptRevisions).toHaveBeenCalledTimes(2);
    });
  });

  it("показывает ошибку восстановления в подтверждении", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.restoreUserscriptRevision.mockResolvedValueOnce(
      failure("Ревизия не найдена")
    );

    await renderLoaded(api);
    const row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );

    fireEvent.click(
      within(row).getByRole("button", { name: "Восстановить ревизию 2" })
    );
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(
      within(dialog).getByRole("button", { name: "Восстановить" })
    );

    expect(
      await within(dialog).findByText("Не удалось восстановить ревизию")
    ).toBeTruthy();
    expect(within(dialog).getByText("Ревизия не найдена")).toBeTruthy();
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(codeEditor()).toHaveValue("return 1;\n");
  });

  it("закрепляет и открепляет ревизию с обновлением списка", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.getUserscriptRevisions
      .mockResolvedValueOnce(envelope([revision({ isPinned: false })]))
      .mockResolvedValueOnce(envelope([revision({ isPinned: true })]))
      .mockResolvedValueOnce(envelope([revision({ isPinned: false })]));
    apiMocks.setUserscriptRevisionPinned
      .mockResolvedValueOnce(envelope(revision({ isPinned: true })))
      .mockResolvedValueOnce(envelope(revision({ isPinned: false })));

    await renderLoaded(api);
    let row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );

    fireEvent.click(
      within(row).getByRole("button", { name: "Закрепить ревизию 2" })
    );

    await waitFor(() => {
      expect(apiMocks.setUserscriptRevisionPinned).toHaveBeenCalledWith(
        2,
        true
      );
    });
    expect(
      await within(historyCard()).findByText("Ревизия закреплена")
    ).toBeTruthy();
    await waitFor(() => {
      expect(
        within(historyCard()).getByRole("button", {
          name: "Открепить ревизию 2",
        })
      ).toBeTruthy();
    });

    row = within(historyCard()).getByTestId("media-cookie-revision-2");
    fireEvent.click(
      within(row).getByRole("button", { name: "Открепить ревизию 2" })
    );

    await waitFor(() => {
      expect(apiMocks.setUserscriptRevisionPinned).toHaveBeenCalledWith(
        2,
        false
      );
    });
    expect(
      await within(historyCard()).findByText("Ревизия откреплена")
    ).toBeTruthy();
    expect(
      within(
        screen.getByTestId("media-cookie-userscript-history-feedback")
      ).getByText(/может исчезнуть при следующем сохранении/)
    ).toBeTruthy();
  });

  it("показывает ошибку закрепления ревизии", async () => {
    const { api, apiMocks } = createApi();

    apiMocks.setUserscriptRevisionPinned.mockRejectedValueOnce(
      new Error("Сеть недоступна")
    );

    await renderLoaded(api);
    const row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );

    fireEvent.click(
      within(row).getByRole("button", { name: "Закрепить ревизию 2" })
    );

    expect(
      await within(historyCard()).findByText("Не удалось закрепить ревизию")
    ).toBeTruthy();
    expect(within(historyCard()).getByText("Сеть недоступна")).toBeTruthy();
  });

  it("обновляет бейдж закрепления активной ревизии в редакторе", async () => {
    const { api } = createApi();

    await renderLoaded(api);
    expect(within(editorCard()).queryByText("Стабильная")).toBeNull();

    const row = await within(historyCard()).findByTestId(
      "media-cookie-revision-2"
    );
    fireEvent.click(
      within(row).getByRole("button", { name: "Закрепить ревизию 2" })
    );

    await waitFor(() => {
      expect(within(editorCard()).getByText("Стабильная")).toBeTruthy();
    });
  });

  it("не показывает значения cookies и не логирует их в консоль", async () => {
    const { api } = createApi();
    const consoleLog = vi.spyOn(console, "log");
    const consoleError = vi.spyOn(console, "error");

    await renderLoaded(api);
    await screen.findByTestId("media-cookie-revision-2");

    expect(consoleLog).not.toHaveBeenCalled();
    expect(consoleError).not.toHaveBeenCalled();
    expect(JSON.stringify(logEntry())).not.toContain("SID=");
    consoleLog.mockRestore();
    consoleError.mockRestore();
  });

  it("сохраняет правки, набранные во время ожидания сохранения", async () => {
    const { api, apiMocks } = createApi();
    const pending = deferred<ReturnType<typeof envelope>>();

    apiMocks.saveUserscript.mockReturnValueOnce(pending.promise);
    await renderLoaded(api);

    fireEvent.change(codeEditor(), { target: { value: "return 2;\n" } });
    fireEvent.click(
      within(editorCard()).getByRole("button", { name: "Сохранить" })
    );
    expect(apiMocks.saveUserscript).toHaveBeenCalledWith("return 2;\n");

    fireEvent.change(codeEditor(), { target: { value: "return 3;\n" } });

    pending.resolve(
      envelope(activeDocument({ revision: 3, content: "return 2;\n" }))
    );

    expect(
      await within(editorCard()).findByText("Userscript сохранён")
    ).toBeTruthy();
    expect(codeEditor()).toHaveValue("return 3;\n");
    expect(
      within(editorCard()).getByTestId("media-cookie-userscript-dirty")
    ).toHaveTextContent("Есть несохранённые изменения");
  });
});
