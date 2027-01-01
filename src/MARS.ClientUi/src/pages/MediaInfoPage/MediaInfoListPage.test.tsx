import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { setupServer } from "msw/node";
import { MemoryRouter, Route, Routes, useParams } from "react-router-dom";
import {
  afterAll,
  afterEach,
  beforeAll,
  beforeEach,
  describe,
  expect,
  it,
  vi,
} from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const mediaData = vi.hoisted(() => ({
  items: [] as Array<Record<string, unknown>>,
  listCalls: 0,
  failList: false,
  failListPayload: false,
  deleteCalls: [] as string[],
  deleteFailure: undefined as string | undefined,
  updateCalls: [] as Array<{
    id: string;
    alertJson: string;
    fields: string[];
    contentType: string | null;
  }>,
  updateFailure: undefined as string | undefined,
  updatePending: undefined as Promise<void> | undefined,
}));

const activationApi = vi.hoisted(() => ({
  getSettings: vi.fn(),
  setPaused: vi.fn(),
}));

const mediaAlertsApi = vi.hoisted(() => ({
  alertsMediaAlertsCreate: vi.fn(),
}));

const server = setupServer(
  http.get("*/api/MediaInfoApi", () => {
    mediaData.listCalls += 1;
    if (mediaData.failList) {
      return HttpResponse.json({
        success: false,
        errorMessage: "Список недоступен",
      });
    }
    if (mediaData.failListPayload) {
      return HttpResponse.json({
        success: false,
        message: "Список недоступен (payload)",
      });
    }
    return HttpResponse.json({ success: true, result: mediaData.items });
  }),
  http.delete("*/api/MediaInfoApi/:id", ({ params }) => {
    mediaData.deleteCalls.push(String(params.id));
    if (mediaData.deleteFailure) {
      return HttpResponse.json({
        success: false,
        message: mediaData.deleteFailure,
      });
    }
    return HttpResponse.json({ success: true });
  }),
  http.put("*/api/MediaInfoApi/:id", async ({ params, request }) => {
    const form = await request.formData();
    const alertJson = String(form.get("AlertJson") ?? "");
    const fields: string[] = [];
    form.forEach((_value, key) => fields.push(key));
    mediaData.updateCalls.push({
      id: String(params.id),
      alertJson,
      fields,
      contentType: request.headers.get("content-type"),
    });

    if (mediaData.updatePending) await mediaData.updatePending;

    if (mediaData.updateFailure) {
      const message = mediaData.updateFailure;
      mediaData.updateFailure = undefined;
      return HttpResponse.json({ success: false, errorMessage: message });
    }

    return HttpResponse.json({
      success: true,
      result: JSON.parse(alertJson) as Record<string, unknown>,
    });
  })
);

beforeAll(() => server.listen({ onUnhandledRequest: "error" }));
afterEach(() => server.resetHandlers());
afterAll(() => server.close());

vi.mock("@/shared/api/manual/voiceActivation", async importOriginal => {
  const actual =
    await importOriginal<
      typeof import("@/shared/api/manual/voiceActivation")
    >();

  class VoiceActivationApi {
    getSettings = activationApi.getSettings;
    setPaused = activationApi.setPaused;
  }

  return { ...actual, VoiceActivationApi };
});

vi.mock("@/shared/api/http-clients/MediaAlerts", () => ({
  MediaAlerts: class {
    alertsMediaAlertsCreate = mediaAlertsApi.alertsMediaAlertsCreate;
  },
}));

import { MediaInfoListPage } from "./MediaInfoListPage";

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter>
        <MediaInfoListPage />
      </MemoryRouter>
    </Providers>
  );

beforeEach(() => {
  activationApi.getSettings.mockReset();
  activationApi.getSettings.mockResolvedValue({
    globalCooldownSeconds: 5,
    perAlertCooldownSeconds: 30,
    transcriptWindowWords: 20,
    isPaused: false,
  });
  activationApi.setPaused.mockReset();
  mediaAlertsApi.alertsMediaAlertsCreate.mockReset();
  mediaAlertsApi.alertsMediaAlertsCreate.mockResolvedValue(undefined);
  mediaData.listCalls = 0;
  mediaData.failList = false;
  mediaData.failListPayload = false;
  mediaData.deleteCalls = [];
  mediaData.deleteFailure = undefined;
  mediaData.updateCalls = [];
  mediaData.updateFailure = undefined;
  mediaData.updatePending = undefined;
});

const mediaItem = {
  id: "media-1",
  textInfo: { triggerWord: "!test" },
  fileInfo: {
    type: "Image",
    filePath: "/media/test.png",
    isLocalFile: true,
    fileName: "test.png",
    extension: "png",
    isFileNotConvertable: false,
  },
  positionInfo: {
    isProportion: false,
    isResizeRequires: false,
    height: 100,
    width: 100,
    isRotated: false,
    rotation: 0,
    xCoordinate: 0,
    yCoordinate: 0,
    randomCoordinates: false,
    isVerticallCenter: false,
    isHorizontalCenter: false,
    isUseOriginalWidthAndHeight: false,
  },
  metaInfo: {
    twitchPointsCost: 10,
    twitchGuid: null,
    vip: false,
    displayName: "Тестовое медиа",
    isLooped: false,
    isFreezeRequired: false,
    duration: 0,
    priority: "Normal",
    volume: 100,
    isEnabled: true,
  },
  stylesInfo: { isBorder: false, isShowLetterbox: false },
};

describe("MediaInfoListPage", () => {
  beforeEach(() => {
    mediaData.items = [];
  });

  it("renders the page heading without crashing", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Медиа-алерты и кастомные награды",
        level: 1,
      })
    ).toBeTruthy();
    expect(screen.getByTestId("button-create")).toBeTruthy();
  });

  it("renders loaded media rows", async () => {
    mediaData.items = [mediaItem];

    renderPage();

    expect(await screen.findByText("Тестовое медиа")).toBeTruthy();
    expect(screen.getByText("test.png")).toBeTruthy();
    expect(screen.getByTestId("cell-title-media-1")).toBeTruthy();
    expect(document.querySelector(".table-scroll")).toBeNull();
  });
});

describe("MediaInfoListPage (взаимодействия)", () => {
  const secondItem = {
    ...mediaItem,
    id: "media-2",
    metaInfo: { ...mediaItem.metaInfo, displayName: "Другое медиа" },
    fileInfo: {
      ...mediaItem.fileInfo,
      fileName: "other.png",
      filePath: "/media/other.png",
    },
  };

  beforeEach(() => {
    mediaData.items = [mediaItem, secondItem];
  });

  it("поиск фильтрует строки, сброс фильтров их возвращает", async () => {
    renderPage();
    await screen.findByText("Тестовое медиа");

    // data-testid у Input.Search висит на обёртке, печатаем во вложенный input.
    const searchInput = screen
      .getByTestId("input-search")
      .querySelector("input");
    fireEvent.change(searchInput as HTMLElement, {
      target: { value: "другое" },
    });

    expect(screen.queryByText("Тестовое медиа")).toBeNull();
    expect(screen.getByText("Другое медиа")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-reset-filters"));

    expect(screen.getByText("Тестовое медиа")).toBeTruthy();
  });

  it("ссылка редактирования ведёт на страницу правки записи", async () => {
    renderPage();
    await screen.findByText("Тестовое медиа");

    const editLink = screen
      .getByTestId("cell-actions-media-1")
      .querySelector("a");
    expect(editLink).toHaveAttribute("href", "/media-info/edit/media-1");
  });

  it("отмена удаления (confirm=false) оставляет строку на месте", async () => {
    vi.stubGlobal(
      "confirm",
      vi.fn(() => false)
    );
    try {
      renderPage();
      await screen.findByText("Тестовое медиа");

      fireEvent.click(screen.getByTestId("button-delete-media-1"));

      expect(globalThis.confirm).toHaveBeenCalled();
      expect(screen.getByText("Тестовое медиа")).toBeTruthy();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("клик по заголовку «Название» меняет порядок сортировки", async () => {
    renderPage();
    await screen.findByText("Тестовое медиа");

    const titleOrder = () =>
      screen
        .getAllByTestId(/^cell-title-/)
        .map(element => element.getAttribute("data-testid"));

    const before = titleOrder();
    fireEvent.click(screen.getByRole("button", { name: /Название/ }));

    expect(titleOrder()).toEqual([...before].reverse());
  });
});

describe("MediaInfoListPage (статусы, сортировки, удаление, ошибки)", () => {
  const makeItem = (
    id: string,
    overrides: {
      displayName?: string;
      fileName?: string;
      filePath?: string;
      type?: string;
      priority?: string;
      duration?: number;
      cost?: number;
      isLocalFile?: boolean;
      twitchGuid?: string | null;
      isFreezeRequired?: boolean;
      triggerWord?: string;
    } = {}
  ) => ({
    ...mediaItem,
    id,
    textInfo: { triggerWord: overrides.triggerWord ?? "!test" },
    fileInfo: {
      ...mediaItem.fileInfo,
      type: overrides.type ?? mediaItem.fileInfo.type,
      filePath: overrides.filePath ?? mediaItem.fileInfo.filePath,
      isLocalFile: overrides.isLocalFile ?? true,
      fileName: overrides.fileName ?? mediaItem.fileInfo.fileName,
    },
    metaInfo: {
      ...mediaItem.metaInfo,
      displayName: overrides.displayName ?? mediaItem.metaInfo.displayName,
      priority: overrides.priority ?? "Normal",
      duration: overrides.duration ?? 0,
      twitchPointsCost: overrides.cost ?? 10,
      twitchGuid: overrides.twitchGuid ?? null,
      isFreezeRequired: overrides.isFreezeRequired ?? false,
    },
  });

  const shownCount = () => screen.getByText(/Показано \d+ из \d+/).textContent;

  beforeEach(() => {
    mediaData.items = [mediaItem];
  });

  it("кнопка «Обновить» перезапрашивает список, ссылка создания ведёт на /create", async () => {
    renderPage();
    await screen.findByText("Тестовое медиа");

    const before = mediaData.listCalls;
    fireEvent.click(screen.getByTestId("button-refresh"));
    await waitFor(() => {
      expect(mediaData.listCalls).toBeGreaterThan(before);
    });

    const create = screen.getByTestId("button-create").closest("a");
    expect(create).toHaveAttribute("href", "/media-info/create");
  });

  it("пустой список показывает empty-state с действиями", async () => {
    mediaData.items = [];
    renderPage();

    expect(
      (await screen.findAllByText("Ничего не найдено")).length
    ).toBeGreaterThan(0);
    expect(
      screen.getByTestId("button-create-empty").closest("a")
    ).toHaveAttribute("href", "/media-info/create");
    fireEvent.click(screen.getByTestId("button-reset-filters-empty"));
    expect(screen.getAllByText("Ничего не найдено").length).toBeGreaterThan(0);
  });

  it("ошибка загрузки показывает alert, «Обновить» повторяет запрос", async () => {
    mediaData.failList = true;
    renderPage();

    expect(await screen.findByText("Ошибка: Список недоступен")).toBeTruthy();

    mediaData.failList = false;
    fireEvent.click(screen.getByTestId("button-refresh"));

    expect(await screen.findByText("Тестовое медиа")).toBeTruthy();
  });

  it.each([
    ["Путь", "cell-path-"],
    ["Тип", "tag-type-"],
    ["Длительность", null],
    ["Приоритет", "tag-priority-"],
    ["Баллы", null],
  ])(
    "сортировка по колонке «%s» меняет порядок строк",
    async (label, testIdPrefix) => {
      // По имени «Альфа» идёт первой, но по всем остальным метрикам второй
      // идёт первой при сортировке по возрастанию — порядок обязан измениться.
      mediaData.items = [
        makeItem("media-a", {
          displayName: "Альфа",
          filePath: "/media/zeta.png",
          type: "Video",
          priority: "Low",
          duration: 120,
          cost: 99,
        }),
        makeItem("media-b", {
          displayName: "Бета",
          filePath: "/media/alpha.png",
          type: "Audio",
          priority: "High",
          duration: 10,
          cost: 5,
        }),
      ];
      renderPage();
      await screen.findByText("Бета");

      const order = () =>
        screen
          .getAllByTestId(/^cell-title-/)
          .map(e => e.getAttribute("data-testid"));
      const before = order();

      fireEvent.click(
        screen.getByRole("button", { name: new RegExp(label as string) })
      );

      expect(order()).not.toEqual(before);
      if (testIdPrefix) {
        expect(
          screen.getAllByTestId(new RegExp(`^${testIdPrefix}`)).length
        ).toBe(2);
      }
    }
  );

  it("сортировка по «Название» учитывает имя файла при пустом displayName", async () => {
    mediaData.items = [
      makeItem("m-fallback", {
        displayName: "",
        fileName: "zzz.png",
        filePath: "/media/zzz.png",
      }),
      makeItem("m-named", {
        displayName: "Alpha",
        fileName: "other.png",
        filePath: "/media/other.png",
      }),
    ];
    renderPage();
    await screen.findByText("Alpha");

    expect(
      screen
        .getAllByTestId(/^cell-title-/)
        .map(element => element.getAttribute("data-testid"))
    ).toEqual(["cell-title-m-named", "cell-title-m-fallback"]);
  });

  it("статусы: приоритеты Low/Normal/High, локальность, награда, freeze, длительность", async () => {
    mediaData.items = [
      makeItem("m-high", {
        displayName: "Высокий",
        priority: "High",
        duration: 65,
        twitchGuid: "reward-uuid-123456",
        isFreezeRequired: true,
        isLocalFile: false,
      }),
      makeItem("m-low", {
        displayName: "Низкий",
        priority: "Low",
        duration: 5,
        triggerWord: "",
      }),
      makeItem("m-normal", {
        displayName: "Обычный",
        priority: "Normal",
        duration: 125,
      }),
    ];
    renderPage();
    await screen.findByText("Высокий");

    expect(screen.getByTestId("tag-priority-m-high")).toHaveTextContent("High");
    expect(screen.getByTestId("tag-priority-m-low")).toHaveTextContent("Low");
    expect(screen.getByTestId("tag-priority-m-normal")).toHaveTextContent(
      "Normal"
    );
    expect(screen.getByTestId("tag-type-m-high")).toBeTruthy();

    const highStatus = screen.getByTestId("cell-status-m-high");
    expect(highStatus).toHaveTextContent("Внешний файл");
    expect(highStatus).toHaveTextContent(/reward-u…123456|reward-uuid-123456/);
    expect(highStatus).toHaveTextContent("Freeze");

    const lowStatus = screen.getByTestId("cell-status-m-low");
    expect(lowStatus).toHaveTextContent("Локальный файл");
    expect(lowStatus).toHaveTextContent("Награда не привязана");
    expect(lowStatus).not.toHaveTextContent("Freeze");

    expect(screen.getByText("1м 05с")).toBeTruthy();
    expect(screen.getByText("5с")).toBeTruthy();
    expect(screen.getByText("2м 05с")).toBeTruthy();
    expect(screen.getAllByText(/Триггер: !test/).length).toBeGreaterThan(0);
  });

  it("пустые имя/файл/путь показывают заглушки", async () => {
    mediaData.items = [
      makeItem("m-empty", {
        displayName: "",
        fileName: "",
        filePath: "",
        triggerWord: "",
      }),
    ];
    renderPage();
    await screen.findByText("Без названия");

    expect(screen.getByText("Без файла")).toBeTruthy();
    expect(screen.getByTestId("cell-path-m-empty")).toHaveTextContent("—");
  });

  it("поиск находит по триггеру, файлу, пути и reward id", async () => {
    mediaData.items = [
      makeItem("m-1", {
        displayName: "Первый",
        fileName: "cat.png",
        filePath: "/media/cat.png",
        triggerWord: "!cat",
        twitchGuid: "guid-unique-1",
      }),
      makeItem("m-2", {
        displayName: "Второй",
        fileName: "dog.png",
        filePath: "/media/dog.png",
        triggerWord: "!dog",
      }),
    ];
    renderPage();
    await screen.findByText("Первый");

    const search = screen
      .getByTestId("input-search")
      .querySelector("input") as HTMLElement;
    const setSearch = (value: string) =>
      fireEvent.change(search, { target: { value } });

    setSearch("!dog");
    expect(screen.queryByText("Первый")).toBeNull();
    expect(screen.getByText("Второй")).toBeTruthy();

    setSearch("cat.png");
    expect(screen.getByText("Первый")).toBeTruthy();
    expect(screen.queryByText("Второй")).toBeNull();

    setSearch("/media/dog");
    expect(screen.getByText("Второй")).toBeTruthy();

    setSearch("guid-unique-1");
    expect(screen.getByText("Первый")).toBeTruthy();
    expect(shownCount()).toContain("Показано 1 из 2");

    setSearch("ничего");
    expect(screen.getAllByText("Ничего не найдено").length).toBeGreaterThan(0);
  });

  it("удаление с подтверждением удаляет строку; имя в confirm — displayName или файл", async () => {
    const confirmMock = vi.fn(() => true);
    vi.stubGlobal("confirm", confirmMock);
    try {
      mediaData.items = [
        makeItem("m-1", { displayName: "" }),
        makeItem("m-2", { displayName: "Второй" }),
      ];
      renderPage();
      expect(await screen.findByTestId("cell-title-m-1")).toHaveTextContent(
        "test.png"
      );

      fireEvent.click(screen.getByTestId("button-delete-m-1"));
      expect(confirmMock).toHaveBeenCalledWith(
        expect.stringContaining("test.png")
      );

      const { waitFor } = await import("@testing-library/react");
      await waitFor(() => {
        expect(mediaData.deleteCalls).toContain("m-1");
      });
      await waitFor(() => {
        expect(screen.queryByTestId("cell-title-m-1")).toBeNull();
      });
      expect(screen.getByText("Второй")).toBeTruthy();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("отказ удаления (success=false) показывает ошибку и оставляет строку", async () => {
    mediaData.deleteFailure = "Запись занята";
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    try {
      renderPage();
      await screen.findByText("Тестовое медиа");

      fireEvent.click(screen.getByTestId("button-delete-media-1"));

      expect(await screen.findByText("Ошибка: Запись занята")).toBeTruthy();
      expect(screen.getByText("Тестовое медиа")).toBeTruthy();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("отказ удаления по сети показывает сообщение ошибки", async () => {
    mediaData.deleteFailure = "Сеть недоступна";
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    try {
      renderPage();
      await screen.findByText("Тестовое медиа");

      fireEvent.click(screen.getByTestId("button-delete-media-1"));

      expect(await screen.findByText("Ошибка: Сеть недоступна")).toBeTruthy();
      expect(screen.getByText("Тестовое медиа")).toBeTruthy();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("фильтры-select открывают списки опций", async () => {
    renderPage();
    await screen.findByText("Тестовое медиа");

    // По одной (видимой без прокрутки виртуального списка) опции на select:
    // клик по опции в jsdom не доходит до onChange antd Select.
    const expectations: Array<[string, string]> = [
      ["select-type-filter", "Image"],
      ["select-priority-filter", "Low"],
      ["select-local-filter", "Локальные"],
      ["select-reward-filter", "Привязана"],
      ["select-keywords-filter", "Есть"],
    ];

    for (const [testId, option] of expectations) {
      const wrapper = screen.getByTestId(testId);
      fireEvent.mouseDown(wrapper);
      // eslint-disable-next-line no-await-in-loop -- последовательное открытие select-ов
      expect(await screen.findByRole("option", { name: option })).toBeTruthy();
      fireEvent.mouseDown(wrapper);
    }
  });

  it("название берётся из файла, если displayName пустой, без дубля второй строки", async () => {
    mediaData.items = [
      makeItem("m-fallback", {
        displayName: "   ",
        fileName: "clip.mp4",
        filePath: "/media/clip.mp4",
      }),
      makeItem("m-nested", {
        displayName: "  Имя  ",
        fileName: "",
        filePath: "Alerts\\dante\\dante.webm",
      }),
      makeItem("m-name-only", {
        displayName: "Имя",
        fileName: "",
        filePath: "",
      }),
    ];
    renderPage();
    await screen.findByText("clip.mp4");

    const fallbackCell = screen.getByTestId("cell-title-m-fallback");
    expect(within(fallbackCell).getAllByText("clip.mp4")).toHaveLength(1);
    expect(fallbackCell).not.toHaveTextContent("Без названия");

    const nestedCell = screen.getByTestId("cell-title-m-nested");
    expect(nestedCell).toHaveTextContent("Имя");
    expect(nestedCell).toHaveTextContent("dante.webm");
    expect(nestedCell).not.toHaveTextContent("Без файла");

    const nameOnlyCell = screen.getByTestId("cell-title-m-name-only");
    expect(nameOnlyCell).toHaveTextContent("Имя");
    expect(nameOnlyCell).toHaveTextContent("Без файла");
  });

  it("колонка «Превью» показывает миниатюру по типу файла", async () => {
    mediaData.items = [
      makeItem("m-img", { type: "Image" }),
      makeItem("m-gif", {
        type: "Gif",
        fileName: "anim.gif",
        filePath: "/media/anim.gif",
      }),
      makeItem("m-video", {
        type: "Video",
        fileName: "clip.mp4",
        filePath: "/media/clip.mp4",
      }),
      makeItem("m-audio", {
        type: "Audio",
        fileName: "sound.mp3",
        filePath: "/media/sound.mp3",
      }),
      makeItem("m-voice", {
        type: "Voice",
        fileName: "voice.ogg",
        filePath: "/media/voice.ogg",
      }),
      makeItem("m-other", {
        type: "TelegramSticker",
        fileName: "sticker.tgs",
        filePath: "/media/sticker.tgs",
      }),
    ];
    renderPage();
    expect(await screen.findByText("Превью")).toBeTruthy();

    expect(
      screen.getByTestId("cell-thumbnail-m-img").querySelector("img")
    ).toBeTruthy();
    expect(
      screen.getByTestId("cell-thumbnail-m-gif").querySelector("img")
    ).toBeTruthy();
    expect(
      screen.getByTestId("cell-thumbnail-m-video").querySelector("video")
    ).toBeTruthy();
    expect(
      screen
        .getByTestId("cell-thumbnail-m-audio")
        .querySelector(".anticon-sound")
    ).toBeTruthy();
    expect(
      screen
        .getByTestId("cell-thumbnail-m-voice")
        .querySelector(".anticon-sound")
    ).toBeTruthy();
    expect(
      screen
        .getByTestId("cell-thumbnail-m-other")
        .querySelector(".anticon-file")
    ).toBeTruthy();
  });
});

describe("MediaInfoListPage (выбор фильтров с клавиатуры и закрытие alert)", () => {
  // Вторая запись: то же отображаемое имя (компаратор сортировки уходит в
  // ветку равенства) и внешний файл (фильтр «Локальные» её отрезает).
  const secondItem = {
    ...mediaItem,
    id: "media-2",
    fileInfo: {
      ...mediaItem.fileInfo,
      fileName: "other.png",
      filePath: "/media/other.png",
      isLocalFile: false,
    },
  };

  beforeEach(() => {
    mediaData.items = [mediaItem, secondItem];
  });

  const shownCount = () => screen.getByText(/Показано \d+ из \d+/).textContent;

  // Как и в MediaInfoFormSections: portal-опции в jsdom не доводят события
  // до rc-select, выбор делается с клавиатуры на combobox (нужен keyCode).
  const pickByKeyboard = async (
    user: ReturnType<typeof userEvent.setup>,
    testId: string,
    arrowDowns: number
  ) => {
    const wrapper = screen.getByTestId(testId);
    const combobox = wrapper.querySelector('[role="combobox"]') as HTMLElement;
    await user.click(combobox);
    for (let index = 0; index < arrowDowns; index += 1) {
      fireEvent.keyDown(combobox, {
        key: "ArrowDown",
        code: "ArrowDown",
        keyCode: 40,
        which: 40,
      });
    }
    fireEvent.keyDown(combobox, {
      key: "Enter",
      code: "Enter",
      keyCode: 13,
      which: 13,
    });
  };

  it("каждый фильтр-select реально фильтрует список", async () => {
    const user = userEvent.setup();
    renderPage();
    expect((await screen.findAllByText("Тестовое медиа")).length).toBe(2);
    expect(shownCount()).toContain("Показано 2 из 2");

    // Все(0) -> Image(1) -> Audio(2): ни одной записи типа Audio.
    await pickByKeyboard(user, "select-type-filter", 2);
    expect(shownCount()).toContain("Показано 0 из 2");
    fireEvent.click(screen.getByTestId("button-reset-filters"));
    expect(shownCount()).toContain("Показано 2 из 2");

    // Все(0) -> Low(1) -> Normal(2) -> High(3): обе записи Normal.
    await pickByKeyboard(user, "select-priority-filter", 3);
    expect(shownCount()).toContain("Показано 0 из 2");
    fireEvent.click(screen.getByTestId("button-reset-filters"));
    expect(shownCount()).toContain("Показано 2 из 2");

    // Все(0) -> Локальные(1): остаётся только локальная запись.
    await pickByKeyboard(user, "select-local-filter", 1);
    expect(shownCount()).toContain("Показано 1 из 2");
    fireEvent.click(screen.getByTestId("button-reset-filters"));
    expect(shownCount()).toContain("Показано 2 из 2");

    // Все(0) -> Привязана(1): ни у одной записи нет reward id.
    await pickByKeyboard(user, "select-reward-filter", 1);
    expect(shownCount()).toContain("Показано 0 из 2");
    fireEvent.click(screen.getByTestId("button-reset-filters"));
    expect(shownCount()).toContain("Показано 2 из 2");

    // Все(0) -> Есть(1) -> Нет(2): у обеих записей триггер "!test".
    await pickByKeyboard(user, "select-keywords-filter", 2);
    expect(shownCount()).toContain("Показано 0 из 2");
    fireEvent.click(screen.getByTestId("button-reset-filters"));
    expect(shownCount()).toContain("Показано 2 из 2");
  });

  it("фильтр «Есть» оставляет записи с непустым ключевым словом", async () => {
    const user = userEvent.setup();
    mediaData.items = [
      {
        ...mediaItem,
        id: "with-keyword",
        textInfo: { ...mediaItem.textInfo, triggerWord: " !слово " },
        metaInfo: { ...mediaItem.metaInfo, displayName: "С ключевым словом" },
      },
      {
        ...mediaItem,
        id: "without-keyword",
        textInfo: { ...mediaItem.textInfo, triggerWord: "   " },
        metaInfo: {
          ...mediaItem.metaInfo,
          displayName: "Без ключевого слова",
        },
      },
    ];
    renderPage();
    await screen.findByText("С ключевым словом");

    await pickByKeyboard(user, "select-keywords-filter", 1);

    expect(shownCount()).toContain("Показано 1 из 2");
    expect(screen.getByTestId("cell-title-with-keyword")).toBeTruthy();
    expect(screen.queryByTestId("cell-title-without-keyword")).toBeNull();
  });

  it("фильтр «Нет» оставляет записи с пустым или пробельным триггером", async () => {
    const user = userEvent.setup();
    mediaData.items = [
      {
        ...mediaItem,
        id: "with-keyword",
        textInfo: { ...mediaItem.textInfo, triggerWord: "!слово" },
        metaInfo: { ...mediaItem.metaInfo, displayName: "С ключевым словом" },
      },
      {
        ...mediaItem,
        id: "without-keyword",
        textInfo: { ...mediaItem.textInfo, triggerWord: "   " },
        metaInfo: {
          ...mediaItem.metaInfo,
          displayName: "Без ключевого слова",
        },
      },
    ];
    renderPage();
    await screen.findByText("Без ключевого слова");

    await pickByKeyboard(user, "select-keywords-filter", 2);

    expect(shownCount()).toContain("Показано 1 из 2");
    expect(screen.queryByTestId("cell-title-with-keyword")).toBeNull();
    expect(screen.getByTestId("cell-title-without-keyword")).toBeTruthy();
  });

  it("фильтр «Внешние» оставляет только внешние файлы", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    // Отдельный рендер: повторный выбор того же select-а в одном дереве
    // rc-select в jsdom ведёт себя нестабильно.
    await pickByKeyboard(user, "select-local-filter", 2);

    expect(shownCount()).toContain("Показано 1 из 2");
    expect(screen.queryByTestId("cell-title-media-1")).toBeNull();
    expect(screen.getByTestId("cell-title-media-2")).toBeTruthy();
  });

  it("закрытие alert обнуляет ошибку удаления", async () => {
    mediaData.deleteFailure = "Запись занята";
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    try {
      renderPage();
      await screen.findAllByText("Тестовое медиа");

      fireEvent.click(screen.getByTestId("button-delete-media-1"));
      expect(await screen.findByText("Ошибка: Запись занята")).toBeTruthy();

      const alert = screen.getByTestId("error-alert");
      const closeButton = alert.querySelector("button");
      expect(closeButton).toBeTruthy();
      fireEvent.click(closeButton as HTMLElement);

      await waitFor(() => {
        expect(screen.queryByText("Ошибка: Запись занята")).toBeNull();
      });
      expect(screen.getAllByText("Тестовое медиа").length).toBe(2);
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("payload с success=false превращается в ошибку загрузки", async () => {
    mediaData.failListPayload = true;
    renderPage();

    expect(
      await screen.findByText("Ошибка: Список недоступен (payload)")
    ).toBeTruthy();
  });
});

describe("MediaInfoListPage (голосовая активация)", () => {
  beforeEach(() => {
    mediaData.items = [mediaItem];
  });

  it("ссылка «Настройки голоса» ведёт на /media-info/voice", async () => {
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    expect(
      screen.getByTestId("button-voice-settings").closest("a")
    ).toHaveAttribute("href", "/media-info/voice");
  });

  it("в шапке показывает статус и переключает паузу распознавания", async () => {
    activationApi.setPaused.mockResolvedValueOnce({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused: true,
    });
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    expect(
      await screen.findByTestId("voice-activation-status")
    ).toHaveTextContent("Распознавание активно");

    fireEvent.click(screen.getByTestId("button-pause-recognition"));
    await waitFor(() => {
      expect(activationApi.setPaused).toHaveBeenCalledWith({ paused: true });
    });
    expect(
      await screen.findByTestId("voice-activation-status")
    ).toHaveTextContent("Распознавание приостановлено");
    expect(screen.getByTestId("button-resume-recognition")).toBeTruthy();

    activationApi.setPaused.mockResolvedValueOnce({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused: false,
    });
    fireEvent.click(screen.getByTestId("button-resume-recognition"));
    await waitFor(() => {
      expect(activationApi.setPaused).toHaveBeenLastCalledWith({
        paused: false,
      });
    });
    expect(
      await screen.findByTestId("voice-activation-status")
    ).toHaveTextContent("Распознавание активно");
  });

  it("ошибка паузы показывается в шапке", async () => {
    activationApi.setPaused.mockRejectedValueOnce(
      new Error("Сервис недоступен")
    );
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.click(await screen.findByTestId("button-pause-recognition"));
    expect(
      await screen.findByTestId("voice-activation-error")
    ).toHaveTextContent("Сервис недоступен");
  });

  it("быстрый switch сохраняет запись через update API и обновляет состояние", async () => {
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    const toggle = screen.getByTestId("switch-voice-activation-media-1");
    expect(toggle).toHaveAttribute("aria-checked", "true");

    fireEvent.click(toggle);
    await waitFor(() => {
      expect(mediaData.updateCalls).toHaveLength(1);
    });

    const update = mediaData.updateCalls[0]!;
    expect(update.id).toBe("media-1");
    // Реальный generated-клиент шлёт FormData с AlertJson без File.
    expect(update.fields).toEqual(["AlertJson"]);
    expect(update.contentType).toMatch(/^multipart\/form-data;/);
    const parsed = JSON.parse(update.alertJson) as {
      metaInfo: { isVoiceActivationEnabled?: boolean; displayName: string };
      fileInfo: { fileName: string };
      textInfo: { triggerWord: string };
    };
    expect(parsed.metaInfo.isVoiceActivationEnabled).toBe(false);
    expect(parsed.metaInfo.displayName).toBe("Тестовое медиа");
    expect(parsed.fileInfo.fileName).toBe("test.png");
    expect(parsed.textInfo.triggerWord).toBe("!test");

    await waitFor(() => {
      expect(
        screen.getByTestId("switch-voice-activation-media-1")
      ).toHaveAttribute("aria-checked", "false");
    });
  });

  it("ошибка update показывает alert и оставляет switch включённым", async () => {
    mediaData.updateFailure = "Не удалось обновить";
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.click(screen.getByTestId("switch-voice-activation-media-1"));
    expect(await screen.findByText("Ошибка: Не удалось обновить")).toBeTruthy();
    expect(
      screen.getByTestId("switch-voice-activation-media-1")
    ).toHaveAttribute("aria-checked", "true");
  });

  it("во время сохранения switch заблокирован", async () => {
    const pending = Promise.withResolvers<void>();
    mediaData.updatePending = pending.promise;
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.click(screen.getByTestId("switch-voice-activation-media-1"));
    const toggle = screen.getByTestId("switch-voice-activation-media-1");
    await waitFor(() => expect(toggle).toBeDisabled());

    pending.resolve();
    await waitFor(() => expect(toggle).not.toBeDisabled());
  });
});

describe("MediaInfoListPage (запуск алерта)", () => {
  const secondItem = {
    ...mediaItem,
    id: "media-2",
    metaInfo: { ...mediaItem.metaInfo, displayName: "Другое медиа" },
    fileInfo: {
      ...mediaItem.fileInfo,
      fileName: "other.png",
      filePath: "/media/other.png",
    },
  };

  beforeEach(() => {
    mediaData.items = [mediaItem, secondItem];
  });

  it("кнопка «Запустить» в строке отправляет эту запись и показывает успех", async () => {
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    expect(screen.getByTestId("button-launch-media-1")).toBeTruthy();
    fireEvent.click(screen.getByTestId("button-launch-media-2"));

    await waitFor(() => {
      expect(mediaAlertsApi.alertsMediaAlertsCreate).toHaveBeenCalledTimes(1);
    });
    expect(
      mediaAlertsApi.alertsMediaAlertsCreate.mock.calls[0]![0]
    ).toMatchObject({
      id: "media-2",
      fileInfo: { filePath: "/media/other.png" },
    });
    expect(
      await screen.findByText("Алерт отправлен в /pyroalerts")
    ).toBeTruthy();
  });

  it("пустой путь к файлу блокирует отправку и показывает inline-ошибку", async () => {
    mediaData.items = [
      {
        ...mediaItem,
        id: "media-nopath",
        fileInfo: { ...mediaItem.fileInfo, filePath: " ".repeat(3) },
      },
    ];
    renderPage();
    await screen.findByText("Тестовое медиа");

    fireEvent.click(screen.getByTestId("button-launch-media-nopath"));

    expect(
      await screen.findByText("Ошибка: У медиа не указан путь к файлу")
    ).toBeTruthy();
    expect(mediaAlertsApi.alertsMediaAlertsCreate).not.toHaveBeenCalled();
    expect(screen.queryByText("Алерт отправлен в /pyroalerts")).toBeNull();
  });

  it("ошибка отправки показывается в inline alert", async () => {
    mediaAlertsApi.alertsMediaAlertsCreate.mockRejectedValueOnce(
      new Error("Сервис недоступен")
    );
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.click(screen.getByTestId("button-launch-media-1"));

    expect(await screen.findByText("Ошибка: Сервис недоступен")).toBeTruthy();
    expect(screen.queryByText("Алерт отправлен в /pyroalerts")).toBeNull();
  });

  it("ошибка после успешной отправки убирает прежний success alert", async () => {
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.click(screen.getByTestId("button-launch-media-1"));
    expect(
      await screen.findByText("Алерт отправлен в /pyroalerts")
    ).toBeTruthy();
    await waitFor(() =>
      expect(screen.getByTestId("button-launch-media-1")).not.toBeDisabled()
    );

    mediaAlertsApi.alertsMediaAlertsCreate.mockRejectedValueOnce(
      new Error("Сервис недоступен")
    );
    fireEvent.click(screen.getByTestId("button-launch-media-1"));

    expect(await screen.findByText("Ошибка: Сервис недоступен")).toBeTruthy();
    expect(screen.queryByText("Алерт отправлен в /pyroalerts")).toBeNull();
  });

  it("во время отправки кнопка строки заблокирована", async () => {
    const pending = Promise.withResolvers<void>();
    mediaAlertsApi.alertsMediaAlertsCreate.mockReturnValueOnce(pending.promise);
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    const button = screen.getByTestId("button-launch-media-1");
    fireEvent.click(button);

    await waitFor(() => expect(button).toBeDisabled());
    pending.resolve();
    await waitFor(() => expect(button).not.toBeDisabled());
  });
});

const EditRouteStub = () => {
  const { id } = useParams<{ id: string }>();
  return <div data-testid="edit-route-stub">Редактирование {id}</div>;
};

describe("MediaInfoListPage (двойной клик по строке)", () => {
  const renderListWithRoutes = () =>
    render(
      <Providers>
        <MemoryRouter initialEntries={["/media-info"]}>
          <Routes>
            <Route path="/media-info" element={<MediaInfoListPage />} />
            <Route path="/media-info/edit/:id" element={<EditRouteStub />} />
          </Routes>
        </MemoryRouter>
      </Providers>
    );

  beforeEach(() => {
    mediaData.items = [mediaItem];
  });

  it("двойной клик по ячейке названия открывает страницу редактирования", async () => {
    renderListWithRoutes();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.doubleClick(screen.getByTestId("cell-title-media-1"));

    expect(await screen.findByTestId("edit-route-stub")).toHaveTextContent(
      "media-1"
    );
  });

  it("двойной клик по кнопкам и switch внутри строки не открывает редактирование", async () => {
    const confirmMock = vi.fn(() => false);
    vi.stubGlobal("confirm", confirmMock);
    try {
      renderListWithRoutes();
      await screen.findAllByText("Тестовое медиа");

      const editButton = screen
        .getByTestId("cell-actions-media-1")
        .querySelector(":scope a button") as HTMLElement;
      fireEvent.doubleClick(editButton);
      fireEvent.doubleClick(screen.getByTestId("button-delete-media-1"));
      fireEvent.doubleClick(
        screen.getByTestId("switch-voice-activation-media-1")
      );

      expect(screen.queryByTestId("edit-route-stub")).toBeNull();
      expect(screen.getByTestId("media-info-list-page")).toBeTruthy();
      expect(confirmMock).not.toHaveBeenCalled();
      expect(mediaData.updateCalls).toHaveLength(0);
    } finally {
      vi.unstubAllGlobals();
    }
  });
});
