import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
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
