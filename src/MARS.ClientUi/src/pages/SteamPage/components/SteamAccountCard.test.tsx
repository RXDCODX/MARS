import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type { SteamAccountDto } from "@/shared/api/steam";

import { Providers } from "@/tests/renderWithProviders";

import { useSteamStore } from "../store/useSteamStore";
import SteamAccountCard from "./SteamAccountCard";

const mocks = vi.hoisted(() => ({
  getAccount: vi.fn(),
  startQr: vi.fn(),
  pollQr: vi.fn(),
  login: vi.fn(),
  deleteAccount: vi.fn(),
}));

vi.mock("@/shared/api/steam", () => ({
  steamApi: {
    getAccount: mocks.getAccount,
    startQr: mocks.startQr,
    pollQr: mocks.pollQr,
    login: mocks.login,
    deleteAccount: mocks.deleteAccount,
  },
}));

const account: SteamAccountDto = {
  id: 1,
  steamId64: "76561198000000000",
  accountName: "pyro",
  createdAtUtc: "2026-01-01T00:00:00Z",
  lastLogonAtUtc: "2026-01-02T00:00:00Z",
  lastError: null,
  hasRefreshToken: true,
};

const renderCard = () =>
  render(
    <Providers>
      <SteamAccountCard />
    </Providers>
  );

const openCredentialsTab = async () => {
  fireEvent.click(screen.getByRole("tab", { name: /Логин и пароль/ }));
  await screen.findByLabelText("Логин Steam");
};

const findPopconfirm = async () => {
  await waitFor(() => {
    expect(document.querySelector(".ant-popconfirm")).not.toBeNull();
  });
  return document.querySelector(".ant-popconfirm") as HTMLElement;
};

describe("SteamAccountCard", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useSteamStore.setState({
      account: null,
      streamers: [],
      targetStates: {},
      isLoading: false,
      error: null,
      qrChallengeUrl: null,
      qrStatus: null,
      loginStatus: null,
    });
    mocks.getAccount.mockResolvedValue(account);
    mocks.startQr.mockResolvedValue({ challengeUrl: "https://qr.example/x" });
    mocks.pollQr.mockResolvedValue({
      status: "pending",
      steamId64: null,
      message: "Ждём подтверждение",
    });
    mocks.login.mockResolvedValue({
      status: "succeeded",
      steamId64: account.steamId64,
      message: null,
    });
    mocks.deleteAccount.mockResolvedValue(undefined);
  });

  it("не подключён: вкладка QR предлагает получить код, клик показывает QR и запускает опрос", async () => {
    renderCard();

    expect(screen.getByText("Не подключён")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: /Получить QR-код/ }));

    await waitFor(() => {
      expect(mocks.startQr).toHaveBeenCalledTimes(1);
    });
    expect(
      await screen.findByRole("img", { name: "QR-код для входа в Steam" })
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Новый QR-код" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Проверить вход/ })).toBeNull();
    expect(
      await screen.findByText("Ожидаем подтверждение входа.")
    ).toBeTruthy();
  });

  it("падение startQr показывает тост с ошибкой", async () => {
    mocks.startQr.mockRejectedValue(new Error("QR недоступен"));
    renderCard();

    fireEvent.click(screen.getByRole("button", { name: /Получить QR-код/ }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("QR недоступен");
    });
  });

  it("открытый QR опрашивается автоматически и показывает ожидание", async () => {
    useSteamStore.setState({ qrChallengeUrl: "https://qr.example/x" });
    renderCard();

    await waitFor(() => {
      expect(mocks.pollQr).toHaveBeenCalledTimes(1);
      expect(document.body.textContent).toContain(
        "Ожидаем подтверждение входа."
      );
    });
  });

  it("успешный автоматический опрос QR подключает аккаунт", async () => {
    useSteamStore.setState({ qrChallengeUrl: "https://qr.example/x" });
    mocks.pollQr.mockResolvedValue({
      status: "succeeded",
      steamId64: account.steamId64,
      message: null,
    });
    renderCard();

    expect(await screen.findByText("Подключён")).toBeTruthy();
    expect(screen.getByText(/Аккаунт подключён/)).toBeTruthy();
    expect(
      screen.queryByRole("button", { name: /Получить QR-код/ })
    ).toBeNull();
  });

  it("ошибка автоматического опроса QR показывает тост", async () => {
    useSteamStore.setState({ qrChallengeUrl: "https://qr.example/x" });
    mocks.pollQr.mockRejectedValue(new Error("QR сервис недоступен"));
    renderCard();

    await waitFor(() => {
      expect(document.body.textContent).toContain("QR сервис недоступен");
    });
  });

  it.each([
    ["pending", "Ожидаем подтверждение входа."],
    ["succeeded", "Вход выполнен."],
    ["failed", "Вход не выполнен."],
  ] as const)("qrStatus=%s показывает «%s»", async (status, text) => {
    useSteamStore.setState({
      qrStatus: {
        status,
        steamId64: null,
        accountName: null,
        message: "деталь статуса",
      },
    });
    renderCard();

    await waitFor(() => {
      expect(document.body.textContent).toContain(text);
      expect(document.body.textContent).toContain("деталь статуса");
    });
  });

  it("вкладка логина: пустой сабмит показывает валидацию", async () => {
    renderCard();
    await openCredentialsTab();

    fireEvent.click(screen.getByRole("button", { name: "Войти" }));

    expect(await screen.findByText("Введите логин Steam")).toBeTruthy();
    expect(await screen.findByText("Введите пароль Steam")).toBeTruthy();
    expect(mocks.login).not.toHaveBeenCalled();
  });

  it("вход по логину: триммит логин, пустой guardCode — null, аккаунт подключается", async () => {
    renderCard();
    await openCredentialsTab();

    fireEvent.change(screen.getByLabelText("Логин Steam"), {
      target: { value: "  pyro  " },
    });
    fireEvent.change(screen.getByLabelText("Пароль"), {
      target: { value: "secret" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Войти" }));

    await waitFor(() => {
      expect(mocks.login).toHaveBeenCalledWith({
        login: "pyro",
        password: "secret",
        guardCode: null,
      });
    });
    expect(await screen.findByText("Подключён")).toBeTruthy();
  });

  it("guard-required: подсказка про письмо, код обязателен и уходит в login", async () => {
    useSteamStore.setState({
      loginStatus: {
        status: "guard-required",
        steamId64: null,
        accountName: null,
        message: "email|example.com",
      },
    });
    mocks.login.mockResolvedValue({
      status: "guard-required",
      steamId64: null,
      message: "email|example.com",
    });
    renderCard();
    await openCredentialsTab();

    await waitFor(() => {
      expect(document.body.textContent).toContain("Steam Guard");
      expect(document.body.textContent).toContain(
        "Введите код из письма на example.com."
      );
    });

    fireEvent.change(screen.getByLabelText("Логин Steam"), {
      target: { value: "pyro" },
    });
    fireEvent.change(screen.getByLabelText("Пароль"), {
      target: { value: "secret" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Войти" }));

    expect(await screen.findByText("Введите код Steam Guard")).toBeTruthy();
    expect(mocks.login).not.toHaveBeenCalled();

    fireEvent.change(screen.getByLabelText("Код Steam Guard"), {
      target: { value: " ABC12 " },
    });
    fireEvent.click(screen.getByRole("button", { name: "Войти" }));

    await waitFor(() => {
      expect(mocks.login).toHaveBeenCalledWith({
        login: "pyro",
        password: "secret",
        guardCode: "ABC12",
      });
    });
  });

  it("loginStatus=failed показывает alert с сообщением", async () => {
    useSteamStore.setState({
      loginStatus: {
        status: "failed",
        steamId64: null,
        accountName: null,
        message: "Неверный пароль",
      },
    });
    renderCard();
    await openCredentialsTab();

    await waitFor(() => {
      expect(document.body.textContent).toContain("Неверный пароль");
    });
  });

  it("падение login показывает тост и не подключает аккаунт", async () => {
    mocks.login.mockRejectedValue(new Error("Steam отказал"));
    renderCard();
    await openCredentialsTab();

    fireEvent.change(screen.getByLabelText("Логин Steam"), {
      target: { value: "pyro" },
    });
    fireEvent.change(screen.getByLabelText("Пароль"), {
      target: { value: "secret" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Войти" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Steam отказал");
    });
    expect(screen.getByText("Не подключён")).toBeTruthy();
  });

  it("подключённый аккаунт: мета и отключение через Popconfirm", async () => {
    useSteamStore.setState({ account });
    renderCard();

    expect(screen.getByText("76561198000000000")).toBeTruthy();
    expect(screen.getByText("pyro")).toBeTruthy();
    expect(screen.getByText("Последний вход")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Отключить/ }));
    const pop = await findPopconfirm();
    fireEvent.click(within(pop).getByRole("button", { name: "Отключить" }));

    await waitFor(() => {
      expect(mocks.deleteAccount).toHaveBeenCalledTimes(1);
      expect(screen.getByText("Не подключён")).toBeTruthy();
    });
  });

  it("аккаунт без имени и с битой датой входа показывает прочерки", async () => {
    useSteamStore.setState({
      account: {
        ...account,
        accountName: null,
        lastLogonAtUtc: "не-дата",
        steamId64: null,
      },
    });
    renderCard();

    expect(screen.getByText("уточняется после входа")).toBeTruthy();
    expect(screen.getAllByText("—").length).toBeGreaterThanOrEqual(2);
  });
});
