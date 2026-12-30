import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const mediaData = vi.hoisted(() => ({
  items: [] as Array<Record<string, unknown>>,
  listCalls: 0,
  failList: false,
  failListPayload: false,
}));

const api = vi.hoisted(() => ({
  remove: vi.fn(),
  update: vi.fn(),
}));

const activationApi = vi.hoisted(() => ({
  getSettings: vi.fn(),
  setPaused: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/MediaInfoApi", () => ({
  MediaInfoApi: class {
    mediaInfoApiList = async () => {
      mediaData.listCalls += 1;
      if (mediaData.failList) {
        throw new Error("Список недоступен");
      }
      if (mediaData.failListPayload) {
        return {
          data: { success: false, message: "Список недоступен (payload)" },
        };
      }
      return {
        data: { success: true, data: mediaData.items },
      };
    };
    mediaInfoApiDelete = api.remove;
    mediaInfoApiUpdate = api.update;
  },
}));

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
  api.update.mockReset();
  api.update.mockImplementation(
    async (_id: string, payload: { AlertJson: string }) => {
      const parsed = JSON.parse(payload.AlertJson) as Record<string, unknown>;
      return { data: { success: true, data: parsed, result: parsed } };
    }
  );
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
    mediaData.listCalls = 0;
    mediaData.failList = false;
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
  });

  it("кнопка «Обновить» перезапрашивает список, ссылка создания ведёт на /create", async () => {
    renderPage();
    await screen.findByText("Тестовое медиа");

    const before = mediaData.listCalls;
    fireEvent.click(screen.getByTestId("button-refresh"));
    expect(mediaData.listCalls).toBeGreaterThan(before);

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
      await screen.findByText("Без названия");

      fireEvent.click(screen.getByTestId("button-delete-m-1"));
      expect(confirmMock).toHaveBeenCalledWith(
        expect.stringContaining("test.png")
      );

      const { waitFor } = await import("@testing-library/react");
      await waitFor(() => {
        expect(api.remove).toHaveBeenCalledWith("m-1");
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
    api.remove.mockResolvedValue({
      data: { success: false, message: "Запись занята" },
    });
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

  it("падение удаления показывает сообщение ошибки", async () => {
    api.remove.mockRejectedValue(new Error("Сеть недоступна"));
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
    ];

    for (const [testId, option] of expectations) {
      const wrapper = screen.getByTestId(testId);
      fireEvent.mouseDown(wrapper);
      // eslint-disable-next-line no-await-in-loop -- последовательное открытие select-ов
      expect(await screen.findByRole("option", { name: option })).toBeTruthy();
      fireEvent.mouseDown(wrapper);
    }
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
    mediaData.failList = false;
    mediaData.failListPayload = false;
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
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
    api.remove.mockResolvedValue({
      data: { success: false, message: "Запись занята" },
    });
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
    mediaData.failList = false;
    mediaData.failListPayload = false;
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
      expect(api.update).toHaveBeenCalledTimes(1);
    });

    const [id, payload] = api.update.mock.calls[0] as [
      string,
      { AlertJson: string },
    ];
    expect(id).toBe("media-1");
    const parsed = JSON.parse(payload.AlertJson) as {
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
    api.update.mockRejectedValueOnce(new Error("Не удалось обновить"));
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.click(screen.getByTestId("switch-voice-activation-media-1"));
    expect(await screen.findByText("Ошибка: Не удалось обновить")).toBeTruthy();
    expect(
      screen.getByTestId("switch-voice-activation-media-1")
    ).toHaveAttribute("aria-checked", "true");
  });

  it("во время сохранения switch заблокирован", async () => {
    const pending = Promise.withResolvers<{
      data: { success: boolean; data: unknown };
    }>();
    api.update.mockReturnValueOnce(pending.promise);
    renderPage();
    await screen.findAllByText("Тестовое медиа");

    fireEvent.click(screen.getByTestId("switch-voice-activation-media-1"));
    const toggle = screen.getByTestId("switch-voice-activation-media-1");
    await waitFor(() => expect(toggle).toBeDisabled());

    pending.resolve({ data: { success: true, data: {} } });
    await waitFor(() => expect(toggle).not.toBeDisabled());
  });
});
