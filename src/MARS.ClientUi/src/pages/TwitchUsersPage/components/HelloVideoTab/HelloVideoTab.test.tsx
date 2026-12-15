import "@testing-library/jest-dom/vitest";

import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { helloVideosApi, type HelloVideoUser } from "@/shared/api/helloVideos";
import { Providers } from "@/tests/renderWithProviders";

vi.mock("@/shared/api/helloVideos", () => ({
  helloVideosApi: {
    list: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    remove: vi.fn(),
    test: vi.fn(),
    twitchUsers: vi.fn(),
    media: vi.fn(),
  },
}));

import HelloVideoTab from "./HelloVideoTab";
import { useHelloVideoStore } from "../../store/useHelloVideoStore";

const api = vi.mocked(helloVideosApi);

const user = (overrides: Partial<HelloVideoUser> = {}): HelloVideoUser => ({
  id: "row-1",
  twitchId: "42",
  displayName: "Pyro",
  userLogin: "pyro",
  mediaInfoId: "media-1",
  isEnabled: true,
  lastTimeNotif: "2026-01-01T10:00:00Z",
  lastAttemptStatus: "played",
  lastAttemptAt: "2026-01-01T10:00:00Z",
  consecutiveFailures: 0,
  ...overrides,
});

const mediaItem = {
  id: "media-1",
  textInfo: { text: "Приветствие Pyro" },
  fileInfo: { type: "Video", fileName: "hello.mp4" },
};

const storeActions = {
  load: vi.fn(async () => {}),
  create: vi.fn(async () => user()),
  update: vi.fn(async () => user()),
  remove: vi.fn(async () => {}),
  test: vi.fn(async () => "attempt-1"),
};

function seedStore(overrides: Partial<HelloVideoUser>[] = [user()] as never) {
  useHelloVideoStore.setState({
    users: overrides as never,
    isLoading: false,
    error: null,
    ...storeActions,
  } as never);
}

const renderTab = () =>
  render(
    <Providers>
      <HelloVideoTab />
    </Providers>
  );

describe("HelloVideoTab", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    storeActions.load.mockResolvedValue(undefined);
    storeActions.create.mockResolvedValue(user());
    storeActions.update.mockResolvedValue(user());
    storeActions.remove.mockResolvedValue(undefined);
    storeActions.test.mockResolvedValue("attempt-1" as never);
    api.media.mockResolvedValue([mediaItem] as never);
    api.twitchUsers.mockResolvedValue([
      { twitchId: "42", userLogin: "pyro", displayName: "Pyro" },
      { twitchId: "77", userLogin: "mira", displayName: "Mira" },
    ] as never);
    seedStore();
    vi.spyOn(globalThis, "confirm").mockReturnValue(true);
  });

  it("рендерит строки таблицы с медиа, статусом и участием", async () => {
    seedStore([
      user(),
      user({
        id: "row-2",
        twitchId: "77",
        displayName: "Mira",
        userLogin: "mira",
        mediaInfoId: "media-unknown",
        isEnabled: false,
        lastAttemptStatus: "failed",
        lastAttemptError: "тайм-аут",
        lastTimeNotif: "2000-01-01T00:00:00Z",
      }),
    ]);
    renderTab();

    expect(await screen.findByText("Pyro")).toBeTruthy();
    expect(screen.getByText("@pyro")).toBeTruthy();
    expect(screen.getByText("Приветствие Pyro")).toBeTruthy();
    expect(screen.getByText("hello.mp4")).toBeTruthy();
    expect(screen.getByText("включён")).toBeTruthy();
    expect(screen.getByText("выключен")).toBeTruthy();
    expect(screen.getByText("показано")).toBeTruthy();
    expect(screen.getByText("провал")).toBeTruthy();
    expect(screen.getByText("тайм-аут")).toBeTruthy();
    expect(screen.getByText("media-unknown")).toBeTruthy();
    // Старые даты (<2001) показываются как «—».
    expect(screen.getAllByText("—").length).toBeGreaterThan(0);
  });

  it("показывает кулдаун, если он ещё не истёк", async () => {
    const future = new Date(Date.now() + 60_000).toISOString();
    seedStore([user({ cooldownUntil: future, lastAttemptStatus: null })]);
    renderTab();

    expect(await screen.findByText(/кулдаун до/)).toBeTruthy();
  });

  it("показывает pending-статус и пустую таблицу без пользователей", async () => {
    seedStore([user({ lastAttemptStatus: "pending" })]);
    renderTab();

    expect(await screen.findByText("ожидает подтверждения")).toBeTruthy();
  });

  it("пустой список показывает подсказку", async () => {
    seedStore([]);
    renderTab();

    expect(
      await screen.findByText("Пока никто не получает приветственное видео")
    ).toBeTruthy();
  });

  it("ошибка стора показывает алерт с повтором", async () => {
    useHelloVideoStore.setState({ error: "сервис недоступен" } as never);
    renderTab();

    expect(await screen.findByText("Ошибка загрузки hello-video")).toBeTruthy();
    expect(screen.getByText("сервис недоступен")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    await waitFor(() => {
      expect(storeActions.load).toHaveBeenCalled();
    });
  });

  it("ручной тест вызывает store.test и показывает уведомление с attemptId", async () => {
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Тест/ }));

    await waitFor(() => {
      expect(storeActions.test).toHaveBeenCalledWith("row-1");
    });
    expect(
      await screen.findByText(/Тест отправлен \(попытка attempt-1\)/)
    ).toBeTruthy();
  });

  it("удаление требует подтверждения и вызывает store.remove", async () => {
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Удалить/ }));

    await waitFor(() => {
      expect(storeActions.remove).toHaveBeenCalledWith("row-1");
    });
    expect(globalThis.confirm).toHaveBeenCalledWith(
      expect.stringContaining("Pyro")
    );
  });

  it("открывает редактирование и сохраняет через store.update", async () => {
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Изменить/ }));

    expect(await screen.findByText("Изменить hello-video")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(storeActions.update).toHaveBeenCalledWith("row-1", {
        mediaInfoId: "media-1",
        isEnabled: true,
      });
    });
  });

  it("создание без медиа показывает ошибку формы", async () => {
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Добавить/ }));
    expect(await screen.findByText("Добавить hello-video")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("Выберите медиа")).toBeTruthy();
    expect(storeActions.create).not.toHaveBeenCalled();
  });

  it("в создании предлагает только пользователей без существующей привязки", async () => {
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Добавить/ }));
    await screen.findByText("Добавить hello-video");

    // NB: клик по опции antd Select внутри Modal в jsdom не доводит выбор до
    // onChange ни одной стандартной последовательностью событий (проверено:
    // mouseDown на input/root, click/mouseDown на обёртке и контенте опции,
    // клавиатура), поэтому путь создания покрыт до открытия списка, а выбор
    // проверяем по составу опций.
    const selects = within(screen.getByRole("dialog")).getAllByRole("combobox");
    fireEvent.mouseDown(selects[0]);

    expect(
      await screen.findByRole("option", { name: "Mira (@mira)" })
    ).toBeTruthy();
    expect(screen.queryByRole("option", { name: "Pyro (@pyro)" })).toBeNull();
  });
});

describe("HelloVideoTab (ошибки, отмена, создание, поллинг теста)", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    storeActions.load.mockResolvedValue(undefined);
    storeActions.create.mockResolvedValue(user());
    storeActions.update.mockResolvedValue(user());
    storeActions.remove.mockResolvedValue(undefined);
    storeActions.test.mockResolvedValue("attempt-1" as never);
    api.media.mockResolvedValue([mediaItem] as never);
    api.twitchUsers.mockResolvedValue([
      { twitchId: "42", userLogin: "pyro", displayName: "Pyro" },
      { twitchId: "77", userLogin: "mira", displayName: "Mira" },
    ] as never);
    seedStore();
    vi.spyOn(globalThis, "confirm").mockReturnValue(true);
  });

  // Клик по portal-опции rc-select в jsdom не доходит до onChange, а
  // клавиатура на combobox с явным keyCode — работает (MediaInfoFormSections).
  const pickByKeyboard = async (
    user: ReturnType<typeof userEvent.setup>,
    combobox: HTMLElement,
    arrowDowns = 0
  ) => {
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

  const dialogComboboxes = () =>
    within(screen.getByRole("dialog")).getAllByRole("combobox");

  it("статус по умолчанию и прочерк для пустых/битых дат", async () => {
    seedStore([
      user({
        id: "row-null",
        lastAttemptStatus: null,
        lastAttemptAt: null,
        lastTimeNotif: null,
        lastAttemptError: null,
      } as never),
      user({
        id: "row-bad",
        displayName: "BadDate",
        lastAttemptStatus: "unknown" as never,
        lastAttemptAt: "не дата",
        lastTimeNotif: "не дата",
      }),
    ]);
    renderTab();

    expect(await screen.findByText("BadDate")).toBeTruthy();
    expect(screen.getAllByText("—").length).toBeGreaterThanOrEqual(4);
    expect(screen.queryByText("показано")).toBeNull();
  });

  it("падение ручного теста показывает уведомление об ошибке", async () => {
    storeActions.test.mockRejectedValue(new Error("драйвер недоступен"));
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Тест/ }));

    expect(
      await screen.findByText(/Не удалось отправить тест: драйвер недоступен/)
    ).toBeTruthy();
  });

  it("падение теста не-Error значением форматируется через String()", async () => {
    storeActions.test.mockRejectedValue("простая строка" as never);
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Тест/ }));

    expect(
      await screen.findByText(/Не удалось отправить тест: простая строка/)
    ).toBeTruthy();
  });

  it("успешный тест перезагружает список примерно через 15 секунд", async () => {
    renderTab();
    await screen.findByText("Pyro");

    vi.useFakeTimers();
    try {
      const before = storeActions.load.mock.calls.length;
      await act(async () => {
        fireEvent.click(screen.getByRole("button", { name: /Тест/ }));
      });
      expect(
        screen.getByText(/Тест отправлен \(попытка attempt-1\)/)
      ).toBeTruthy();
      expect(storeActions.load.mock.calls.length).toBe(before);

      act(() => {
        vi.advanceTimersByTime(15_000);
      });

      expect(storeActions.load.mock.calls.length).toBeGreaterThan(before);
    } finally {
      vi.useRealTimers();
    }
  });

  it("уведомление о тесте закрывается по крестику", async () => {
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Тест/ }));
    const notice = await screen.findByText(/Тест отправлен/);
    const alertBox = notice.closest(".ant-alert") as HTMLElement;
    fireEvent.click(within(alertBox).getByRole("button"));

    await waitFor(() => {
      expect(screen.queryByText(/Тест отправлен/)).toBeNull();
    });
  });

  it("отказ от подтверждения удаления не вызывает remove", async () => {
    vi.mocked(globalThis.confirm).mockReturnValue(false);
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Удалить/ }));

    expect(storeActions.remove).not.toHaveBeenCalled();
  });

  it("падение удаления показывает уведомление", async () => {
    storeActions.remove.mockRejectedValue(new Error("не удалилось"));
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Удалить/ }));

    expect(
      await screen.findByText(/Не удалось удалить: не удалилось/)
    ).toBeTruthy();
  });

  it("падение сохранения правок показывает ошибку формы", async () => {
    storeActions.update.mockRejectedValue(new Error("конфликт версий"));
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Изменить/ }));
    await screen.findByText("Изменить hello-video");
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("конфликт версий")).toBeTruthy();
    expect(screen.getByText("Изменить hello-video")).toBeTruthy();
  });

  it("падение сохранения не-Error значением показывает String(ошибку)", async () => {
    storeActions.update.mockRejectedValue("строковый отказ" as never);
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Изменить/ }));
    await screen.findByText("Изменить hello-video");
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("строковый отказ")).toBeTruthy();
  });

  it("Отмена в модалке закрывает её без сохранения", async () => {
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Изменить/ }));
    await screen.findByText("Изменить hello-video");

    fireEvent.click(
      within(screen.getByRole("dialog")).getByRole("button", {
        name: "Отмена",
      })
    );

    // antd держит закрытую модалку в DOM (destroyOnClose не задан) — проверяем
    // по видимости, а не по отсутствию узла.
    await waitFor(() => {
      expect(screen.getByText("Изменить hello-video")).not.toBeVisible();
    });
    expect(storeActions.update).not.toHaveBeenCalled();
  });

  it("создание с медиа, но без пользователя Twitch показывает ошибку поля", async () => {
    const user = userEvent.setup();
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Добавить/ }));
    await screen.findByText("Добавить hello-video");

    // comboboxes[1] — медиа; единственная опция, Enter выбирает активную.
    await pickByKeyboard(user, dialogComboboxes()[1]!);
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(
      await screen.findByText("Выберите пользователя Twitch")
    ).toBeTruthy();
    expect(storeActions.create).not.toHaveBeenCalled();
  });

  it("создание с пользователем и медиа вызывает create и закрывает модалку", async () => {
    const user = userEvent.setup();
    renderTab();
    await screen.findByText("Pyro");

    fireEvent.click(screen.getByRole("button", { name: /Добавить/ }));
    await screen.findByText("Добавить hello-video");

    await pickByKeyboard(user, dialogComboboxes()[0]!);
    await pickByKeyboard(user, dialogComboboxes()[1]!);
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(storeActions.create).toHaveBeenCalledWith({
        twitchId: "77",
        mediaInfoId: "media-1",
        isEnabled: true,
      });
    });
    await waitFor(() => {
      expect(screen.getByText("Добавить hello-video")).not.toBeVisible();
    });
  });
});
