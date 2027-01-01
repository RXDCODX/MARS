import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import toast from "react-hot-toast";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type {
  SteamAccountDto,
  SteamStreamerDto,
  SteamTargetDto,
  SteamTargetStateDto,
} from "@/shared/api/steam";

import { Providers } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  getAccount: vi.fn(),
  listStreamers: vi.fn(),
  getState: vi.fn(),
  createStreamer: vi.fn(),
  updateStreamer: vi.fn(),
  deleteStreamer: vi.fn(),
  createTarget: vi.fn(),
  updateTarget: vi.fn(),
  deleteTarget: vi.fn(),
  inviteTarget: vi.fn(),
  resolve: vi.fn(),
  startQr: vi.fn(),
  pollQr: vi.fn(),
  login: vi.fn(),
  deleteAccount: vi.fn(),
  getSettings: vi.fn(),
  updateSettings: vi.fn(),
}));

vi.mock("@/shared/api/steam", () => ({
  steamApi: {
    getAccount: mocks.getAccount,
    listStreamers: mocks.listStreamers,
    getState: mocks.getState,
    createStreamer: mocks.createStreamer,
    updateStreamer: mocks.updateStreamer,
    deleteStreamer: mocks.deleteStreamer,
    createTarget: mocks.createTarget,
    updateTarget: mocks.updateTarget,
    deleteTarget: mocks.deleteTarget,
    inviteTarget: mocks.inviteTarget,
    resolve: mocks.resolve,
    startQr: mocks.startQr,
    pollQr: mocks.pollQr,
    login: mocks.login,
    deleteAccount: mocks.deleteAccount,
    getSettings: mocks.getSettings,
    updateSettings: mocks.updateSettings,
  },
}));

vi.mock("./store/useSteamHub", () => ({
  useSteamHub: () => undefined,
}));

import { useSteamStore } from "./store/useSteamStore";
import SteamPage from "./SteamPage";

const account: SteamAccountDto = {
  id: 1,
  steamId64: "76561198000000000",
  accountName: "pyro",
  createdAtUtc: "2026-01-01T00:00:00Z",
  lastLogonAtUtc: "2026-01-02T00:00:00Z",
  lastError: null,
  hasRefreshToken: true,
};

const longTemplate =
  "🎮 {game}: лобби открыто — {link} · участников {members}/{max} · роль {role} · статус {status} · id {lobbyId} · appid {appid}";

const target: SteamTargetDto = {
  id: 10,
  streamerId: 1,
  steamId64: "76561198000000001",
  discordUserId: null,
  appIds: [730, 440],
  isEnabled: true,
  messageTemplate: longTemplate,
  sendNonJoinableLobbies: true,
  lastAppId: null,
  lastLobbyId: null,
  lastDestination: null,
  updatedAtUtc: "2026-01-01T00:00:00Z",
};

const streamer: SteamStreamerDto = {
  id: 1,
  twitchLogin: "pyro",
  twitchId: null,
  discordGuildId: "1",
  discordChannelId: "2",
  isEnabled: true,
  createdAtUtc: "2026-01-01T00:00:00Z",
  updatedAtUtc: "2026-01-01T00:00:00Z",
  targets: [target],
};

const state: SteamTargetStateDto = {
  targetId: 10,
  steamId64: target.steamId64,
  streamerTwitchLogin: "pyro",
  appId: 730,
  lobbyId: "123",
  status: "в лобби",
  updatedAtUtc: "2026-01-01T00:00:00Z",
};

const renderPage = () =>
  render(
    <Providers>
      <SteamPage />
    </Providers>
  );

const resetStore = () => {
  useSteamStore.setState({
    account: null,
    streamers: [],
    targetStates: {},
    isLoading: true,
    error: null,
    qrChallengeUrl: null,
    qrStatus: null,
    loginStatus: null,
    settings: null,
  });
};

afterEach(() => {
  toast.remove();
});

describe("SteamPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    resetStore();
    mocks.getAccount.mockResolvedValue(null);
    mocks.listStreamers.mockResolvedValue([]);
    mocks.getState.mockResolvedValue([]);
    mocks.getSettings.mockResolvedValue({ forwardLobbyInvites: true });
  });

  it("показывает отключённый аккаунт и пустые списки", async () => {
    renderPage();

    expect(await screen.findByText("Не подключён")).toBeInTheDocument();
    expect(await screen.findByText(/Стримеров пока нет/)).toBeInTheDocument();
    expect(screen.getByText(/Цели появятся/)).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: /Получить QR-код/ })
    ).toBeInTheDocument();
  });

  it("показывает ошибку загрузки и повтор", async () => {
    mocks.listStreamers.mockRejectedValue(new Error("сервис недоступен"));

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить данные Steam")
    ).toBeInTheDocument();
    expect(screen.getByText("сервис недоступен")).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Повторить" })
    ).toBeInTheDocument();
  });

  it("показывает подключённый аккаунт, цели и живой статус", async () => {
    mocks.getAccount.mockResolvedValue(account);
    mocks.listStreamers.mockResolvedValue([streamer]);
    mocks.getState.mockResolvedValue([state]);

    renderPage();

    expect(await screen.findByText("Подключён")).toBeInTheDocument();
    expect(screen.getByText(/Аккаунт подключён/)).toBeInTheDocument();
    expect((await screen.findAllByText("pyro")).length).toBeGreaterThan(0);
    expect(screen.getByText("В лобби")).toBeInTheDocument();
    expect(screen.getByText("730, 440")).toBeInTheDocument();
    expect(screen.getByText(longTemplate)).toBeInTheDocument();
  });

  it("показывает SteamID64, а без него — что он уточняется", async () => {
    mocks.getAccount.mockResolvedValue({ ...account, steamId64: null });

    const first = renderPage();

    expect(
      await screen.findByText("уточняется после входа")
    ).toBeInTheDocument();
    expect(screen.queryByText("null")).not.toBeInTheDocument();

    first.unmount();
    resetStore();

    mocks.getAccount.mockResolvedValue(account);
    renderPage();

    expect(await screen.findByText("76561198000000000")).toBeInTheDocument();
    expect(
      screen.queryByText("уточняется после входа")
    ).not.toBeInTheDocument();
  });

  it("показывает ошибку аккаунта из LastError", async () => {
    mocks.getAccount.mockResolvedValue({
      ...account,
      lastError: "Steam недоступен",
    });

    renderPage();

    expect(
      await screen.findByText("Steam сообщает об ошибке входа")
    ).toBeInTheDocument();
    expect(screen.getByText(/Steam недоступен/)).toBeInTheDocument();
    expect(screen.getByText("Сбой входа")).toBeInTheDocument();
  });
});

describe("SteamPage (таблицы, модалки, удаление, обновление)", () => {
  const disabledStreamer: SteamStreamerDto = {
    ...streamer,
    id: 2,
    twitchLogin: "offstreamer",
    isEnabled: false,
    discordGuildId: null,
    discordChannelId: null,
    targets: [
      {
        ...target,
        id: 11,
        steamId64: "76561198000000002",
        appIds: [],
        isEnabled: false,
        messageTemplate: null,
        sendNonJoinableLobbies: false,
        discordUserId: "123456789012345678",
      },
    ],
  };

  const findPopconfirm = async () => {
    await waitFor(() => {
      expect(document.querySelector(".ant-popconfirm")).not.toBeNull();
    });
    return document.querySelector(".ant-popconfirm") as HTMLElement;
  };

  beforeEach(() => {
    vi.clearAllMocks();
    resetStore();
    mocks.getAccount.mockResolvedValue(account);
    mocks.listStreamers.mockResolvedValue([streamer]);
    mocks.getState.mockResolvedValue([state]);
    mocks.createStreamer.mockResolvedValue(streamer);
    mocks.updateStreamer.mockResolvedValue(streamer);
    mocks.deleteStreamer.mockResolvedValue(undefined);
    mocks.createTarget.mockResolvedValue(target);
    mocks.updateTarget.mockResolvedValue(target);
    mocks.deleteTarget.mockResolvedValue(undefined);
    mocks.inviteTarget.mockResolvedValue("Запрос в друзья отправлен.");
    mocks.getSettings.mockResolvedValue({ forwardLobbyInvites: true });
    mocks.updateSettings.mockResolvedValue({ forwardLobbyInvites: true });
  });

  it("повтор после ошибки загрузки восстанавливает страницу", async () => {
    mocks.listStreamers.mockRejectedValueOnce(new Error("сервис недоступен"));

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить данные Steam")
    ).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(await screen.findByText("Подключён")).toBeInTheDocument();
  });

  it("кнопка «Обновить» перезапрашивает данные", async () => {
    renderPage();
    await screen.findByText("Подключён");

    const before = mocks.listStreamers.mock.calls.length;
    fireEvent.click(
      screen.getByRole("button", { name: /Обновить данные Steam/ })
    );

    await waitFor(() => {
      expect(mocks.listStreamers.mock.calls.length).toBeGreaterThan(before);
    });
  });

  it("ветви строк: выключенный стример/цель, пустые appid и шаблон, маршрут Twitch, нет данных статуса", async () => {
    mocks.listStreamers.mockResolvedValue([disabledStreamer]);

    renderPage();

    expect((await screen.findAllByText("offstreamer")).length).toBeGreaterThan(
      0
    );
    expect(screen.getByText("выключен")).toBeInTheDocument();
    expect(screen.getByText("стример выключен")).toBeInTheDocument();
    expect(screen.getByText("76561198000000002")).toBeInTheDocument();
    // Пустые appid и Discord для стримера рендерятся прочерками.
    expect(screen.getAllByText("—").length).toBeGreaterThanOrEqual(2);
    expect(screen.getByText("по умолчанию")).toBeInTheDocument();
    expect(screen.getByText("пропускать")).toBeInTheDocument();
    expect(screen.getByText("выключена")).toBeInTheDocument();
    // Нет discordUserId у цели по умолчанию (target без него — у streamer.target),
    // плюс «Нет данных» в колонке проверки.
    expect(screen.getAllByText("Нет данных").length).toBeGreaterThanOrEqual(1);
  });

  it("цель с Discord-маршрутом и статус «не в друзьях» рендерятся", async () => {
    mocks.getState.mockResolvedValue([{ ...state, status: "не в друзьях" }]);
    const streamerWithDiscordTarget: SteamStreamerDto = {
      ...streamer,
      targets: [{ ...target, discordUserId: "123456789012345678" }],
    };
    mocks.listStreamers.mockResolvedValue([streamerWithDiscordTarget]);

    renderPage();

    expect(await screen.findByText("Не в друзьях")).toBeInTheDocument();
    expect(screen.getAllByText("Discord").length).toBeGreaterThan(0);
    expect(screen.getByText("отправлять")).toBeInTheDocument();
    expect(screen.getByText("включена")).toBeInTheDocument();
  });

  it("создание стримера через модалку вызывает createStreamer", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);

    fireEvent.click(screen.getByRole("button", { name: /Добавить стримера/ }));
    expect(await screen.findByText("Новый стример")).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Логин Twitch"), {
      target: { value: "newstreamer" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(mocks.createStreamer).toHaveBeenCalledWith(
        expect.objectContaining({ twitchLogin: "newstreamer" })
      );
    });
  });

  it("редактирование стримера через модалку вызывает updateStreamer", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);

    fireEvent.click(screen.getAllByRole("button", { name: "Изменить" })[0]);
    expect(await screen.findByText("Изменить стримера")).toBeInTheDocument();
    expect(screen.getByLabelText<HTMLInputElement>("Логин Twitch")).toHaveValue(
      "pyro"
    );

    fireEvent.change(screen.getByLabelText("Логин Twitch"), {
      target: { value: "pyro2" },
    });
    // Фикстурные guild/channel «1»/«2» не проходят валидацию модалки
    // (нужно 5–25 цифр) — очищаем необязательные поля.
    const [guildInput, channelInput] = screen.getAllByPlaceholderText(
      "Например: 123456789012345678"
    );
    fireEvent.change(guildInput!, { target: { value: "" } });
    fireEvent.change(channelInput!, { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(mocks.updateStreamer).toHaveBeenCalledWith(
        1,
        expect.objectContaining({ twitchLogin: "pyro2" })
      );
    });
  });

  it("удаление стримера через Popconfirm вызывает deleteStreamer; отмена — нет", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);

    fireEvent.click(screen.getAllByRole("button", { name: "Удалить" })[0]);
    const pop = await findPopconfirm();
    fireEvent.click(within(pop).getByRole("button", { name: "Отмена" }));
    expect(mocks.deleteStreamer).not.toHaveBeenCalled();

    fireEvent.click(screen.getAllByRole("button", { name: "Удалить" })[0]);
    const pop2 = await findPopconfirm();
    fireEvent.click(within(pop2).getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(mocks.deleteStreamer).toHaveBeenCalledWith(1);
    });
  });

  it("«Добавить цель» без стримеров показывает подсказку", async () => {
    mocks.listStreamers.mockResolvedValue([]);

    renderPage();
    await screen.findByText(/Стримеров пока нет/);

    fireEvent.click(screen.getByRole("button", { name: /Добавить цель/ }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Сначала добавьте стримера");
    });
  });

  it("создание цели открывает TargetFormModal, редактирование — с заполненным SteamID", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);

    fireEvent.click(screen.getByRole("button", { name: /Добавить цель/ }));
    expect(await screen.findByText("Новая цель")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));
    await waitFor(() => {
      expect(screen.queryByText("Новая цель")).toBeNull();
    });

    fireEvent.click(
      screen.getAllByRole("button", { name: "Изменить" }).at(-1)!
    );
    expect(await screen.findByText("Изменить цель")).toBeInTheDocument();
    expect(
      screen.getByLabelText<HTMLInputElement>(/SteamID64 или ссылка/)
    ).toHaveValue(target.steamId64);
  });

  it("удаление цели через Popconfirm вызывает deleteTarget", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);

    fireEvent.click(screen.getAllByRole("button", { name: "Удалить" }).at(-1)!);
    const pop = await findPopconfirm();
    fireEvent.click(within(pop).getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(mocks.deleteTarget).toHaveBeenCalledWith(target.id);
    });
  });

  it("падение deleteStreamer показывает тост с ошибкой", async () => {
    mocks.deleteStreamer.mockRejectedValue(new Error("Стример занят"));
    renderPage();
    await screen.findByText(/Аккаунт подключён/);

    fireEvent.click(screen.getAllByRole("button", { name: "Удалить" })[0]);
    const pop = await findPopconfirm();
    fireEvent.click(within(pop).getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Стример занят");
    });
  });

  it("onClose модалки стримера (Отмена) закрывает её", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);
    fireEvent.click(screen.getByRole("button", { name: /Добавить стримера/ }));
    expect(await screen.findByText("Новый стример")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));
    await waitFor(() => {
      expect(screen.queryByText("Новый стример")).toBeNull();
    });
  });

  it("создание цели через модалку вызывает createTarget (handleSaveTarget create)", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);
    fireEvent.click(screen.getByRole("button", { name: /Добавить цель/ }));
    expect(await screen.findByText("Новая цель")).toBeInTheDocument();
    fireEvent.change(
      screen.getByLabelText<HTMLInputElement>(/SteamID64 или ссылка/),
      {
        target: { value: target.steamId64 },
      }
    );
    fireEvent.change(screen.getByLabelText<HTMLInputElement>(/Appid игр/), {
      target: { value: "730" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));
    await waitFor(() => {
      expect(mocks.createTarget).toHaveBeenCalled();
    });
    expect(mocks.createTarget.mock.calls[0]![0]).toBe(1);
  });

  it("редактирование цели вызывает updateTarget (handleSaveTarget edit)", async () => {
    renderPage();
    await screen.findByText(/Аккаунт подключён/);
    fireEvent.click(
      screen.getAllByRole("button", { name: "Изменить" }).at(-1)!
    );
    expect(await screen.findByText("Изменить цель")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));
    await waitFor(() => {
      expect(mocks.updateTarget).toHaveBeenCalledWith(
        target.id,
        expect.objectContaining({ steamId64: target.steamId64 })
      );
    });
  });

  it("скрывает кнопку «Пригласить» для статусов «в лобби» и «не в лобби»", async () => {
    mocks.getState.mockResolvedValue([{ ...state, status: "в лобби" }]);
    const first = renderPage();
    expect(await screen.findByText("В лобби")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Пригласить" })
    ).not.toBeInTheDocument();
    first.unmount();

    resetStore();
    mocks.getState.mockResolvedValue([{ ...state, status: "не в лобби" }]);
    renderPage();
    expect(await screen.findByText("Не в лобби")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Пригласить" })
    ).not.toBeInTheDocument();
  });

  it("приглашает цель со статусом «не в друзьях» и показывает текст сервиса", async () => {
    mocks.getState.mockResolvedValue([{ ...state, status: "не в друзьях" }]);
    mocks.inviteTarget.mockResolvedValue("Цель уже в друзьях.");
    renderPage();

    const button = await screen.findByRole("button", { name: "Пригласить" });
    fireEvent.click(button);

    await waitFor(() => {
      expect(mocks.inviteTarget).toHaveBeenCalledWith(target.id);
    });
    const toastText = await screen.findByText("Цель уже в друзьях.");
    expect(toastText.closest('[class*="hotToastSuccess"]')).not.toBeNull();
  });

  it("показывает тост ошибки, если приглашение не отправлено", async () => {
    mocks.getState.mockResolvedValue([{ ...state, status: "не в друзьях" }]);
    mocks.inviteTarget.mockRejectedValue(new Error("Бот не авторизован"));
    renderPage();

    fireEvent.click(await screen.findByRole("button", { name: "Пригласить" }));

    const toastText = await screen.findByText("Бот не авторизован");
    expect(toastText.closest('[class*="hotToastError"]')).not.toBeNull();
  });

  it("показывает запасной текст ошибки приглашения", async () => {
    mocks.getState.mockResolvedValue([{ ...state, status: "не в друзьях" }]);
    mocks.inviteTarget.mockRejectedValue(undefined);
    renderPage();

    fireEvent.click(await screen.findByRole("button", { name: "Пригласить" }));

    const toastText = await screen.findByText(
      "Не удалось отправить запрос в друзья"
    );
    expect(toastText.closest('[class*="hotToastError"]')).not.toBeNull();
  });

  it("показывает колонку «Проверка» с зелёной точкой, текстом и подсказкой", async () => {
    mocks.getState.mockResolvedValue([
      {
        ...state,
        check: {
          isOk: true,
          code: "ok",
          message: "Ничего не мешает",
        },
      },
    ]);

    renderPage();

    expect(
      await screen.findByRole("columnheader", { name: "Проверка" })
    ).toBeInTheDocument();
    const checkText = await screen.findByText("Ничего не мешает");
    expect(
      checkText
        .closest(".ant-badge-status")
        ?.querySelector(".ant-badge-status-dot")
    ).toHaveClass("ant-badge-status-success");

    fireEvent.mouseEnter(checkText);
    expect(
      await screen.findByText(/Цель в сети, presence приходит/)
    ).toBeInTheDocument();
  });

  it("показывает красную проверку и подсказку по коду ошибки", async () => {
    mocks.getState.mockResolvedValue([
      {
        ...state,
        check: {
          isOk: false,
          code: "not-friend",
          message: "Цель не в друзьях у бота",
        },
      },
    ]);

    renderPage();

    const checkText = await screen.findByText("Цель не в друзьях у бота");
    expect(
      checkText
        .closest(".ant-badge-status")
        ?.querySelector(".ant-badge-status-dot")
    ).toHaveClass("ant-badge-status-error");

    fireEvent.mouseEnter(checkText);
    expect(
      await screen.findByText(/должна быть в друзьях у бот-аккаунта/)
    ).toBeInTheDocument();
  });

  it("переключает пересылку приглашений и показывает тост успеха", async () => {
    mocks.getSettings.mockResolvedValue({ forwardLobbyInvites: true });
    mocks.updateSettings.mockResolvedValue({ forwardLobbyInvites: false });
    renderPage();

    const toggle = await screen.findByRole("switch", {
      name: "Пересылать приглашения из ЛС",
    });
    await waitFor(() => {
      expect(toggle).toBeChecked();
    });

    fireEvent.click(toggle);

    await waitFor(() => {
      expect(mocks.updateSettings).toHaveBeenCalledWith({
        forwardLobbyInvites: false,
      });
    });
    await waitFor(() => {
      expect(toggle).not.toBeChecked();
    });
    expect(
      await screen.findByText("Пересылка приглашений выключена")
    ).toBeInTheDocument();
  });

  it("при ошибке сохранения настроек показывает тост и оставляет переключатель прежним", async () => {
    mocks.getSettings.mockResolvedValue({ forwardLobbyInvites: true });
    mocks.updateSettings.mockRejectedValue(new Error("Настройки недоступны"));
    renderPage();

    const toggle = await screen.findByRole("switch", {
      name: "Пересылать приглашения из ЛС",
    });
    await waitFor(() => {
      expect(toggle).toBeChecked();
    });

    fireEvent.click(toggle);

    const toastText = await screen.findByText("Настройки недоступны");
    expect(toastText.closest('[class*="hotToastError"]')).not.toBeNull();
    expect(toggle).toBeChecked();
  });

  it("при сбое загрузки настроек показывает выключенный и недоступный переключатель", async () => {
    mocks.getSettings.mockRejectedValue(new Error("настройки недоступны"));
    renderPage();

    const toggle = await screen.findByRole("switch", {
      name: "Пересылать приглашения из ЛС",
    });

    await waitFor(() => {
      expect(toggle).toBeDisabled();
    });
    expect(toggle).not.toBeChecked();
  });

  it("блокирует кнопку «Пригласить» на время запроса", async () => {
    mocks.getState.mockResolvedValue([{ ...state, status: "не в друзьях" }]);
    const { promise, resolve } = Promise.withResolvers<string>();
    mocks.inviteTarget.mockReturnValue(promise);
    renderPage();

    const button = await screen.findByRole("button", { name: "Пригласить" });
    fireEvent.click(button);

    await waitFor(() => {
      expect(button).toBeDisabled();
    });
    expect(button).toHaveClass("ant-btn-loading");
    fireEvent.click(button);
    expect(mocks.inviteTarget).toHaveBeenCalledTimes(1);

    resolve("Запрос в друзья отправлен.");
    expect(
      await screen.findByText("Запрос в друзья отправлен.")
    ).toBeInTheDocument();
    await waitFor(() => {
      expect(button).not.toBeDisabled();
    });
  });
});
