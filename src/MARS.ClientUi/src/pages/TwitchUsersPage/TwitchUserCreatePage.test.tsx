import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({ create: vi.fn() }));

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: class {
    twitchUsersCreate = api.create;
  },
}));

import TwitchUserCreatePage from "./TwitchUserCreatePage";

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter initialEntries={["/twitch-users/create"]}>
        <Routes>
          <Route
            path="/twitch-users/create"
            element={<TwitchUserCreatePage />}
          />
          <Route
            path="/twitch-users"
            element={<div>Список пользователей</div>}
          />
        </Routes>
      </MemoryRouter>
    </Providers>
  );

const fill = (testId: string, value: string) =>
  fireEvent.change(screen.getByTestId(testId), { target: { value } });

describe("TwitchUserCreatePage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.create.mockResolvedValue({ data: { success: true, data: {} } });
  });

  it("рендерит форму создания", () => {
    renderPage();

    expect(screen.getByTestId("twitch-user-create-page")).toBeTruthy();
    expect(screen.getByTestId("input-twitch-id")).toBeTruthy();
    expect(screen.getByText("Новый пользователь")).toBeTruthy();
  });

  it("пошагово требует Twitch ID, User Login и Display Name", async () => {
    renderPage();

    fireEvent.click(screen.getByTestId("button-create"));
    expect(await screen.findByText("Twitch ID обязателен")).toBeTruthy();
    expect(api.create).not.toHaveBeenCalled();

    fill("input-twitch-id", "42");
    fireEvent.click(screen.getByTestId("button-create"));
    expect(await screen.findByText("User Login обязателен")).toBeTruthy();

    fill("input-user-login", "pyro");
    fireEvent.click(screen.getByTestId("button-create"));
    expect(await screen.findByText("Display Name обязателен")).toBeTruthy();
    expect(api.create).not.toHaveBeenCalled();
  });

  it("создаёт пользователя с корректным payload и уходит к списку", async () => {
    renderPage();

    fill("input-twitch-id", " 42 ");
    fill("input-user-login", "pyro");
    fill("input-display-name", "Pyro");
    fill("input-chat-color", "#FF0000");
    fireEvent.click(screen.getByTestId("checkbox-is-moderator"));

    fireEvent.click(screen.getByTestId("button-create"));

    await waitFor(() => {
      expect(api.create).toHaveBeenCalledWith({
        twitchId: "42",
        userLogin: "pyro",
        displayName: "Pyro",
        profileImageUrl: undefined,
        chatColor: "#FF0000",
        isModerator: true,
        isVip: false,
        isInBlockList: false,
        aliasNickname: undefined,
      });
    });
    expect(await screen.findByText("Список пользователей")).toBeTruthy();
  });

  it("показывает серверную ошибку при success=false", async () => {
    api.create.mockResolvedValue({
      data: { success: false, message: "Такой пользователь уже есть" },
    });
    renderPage();

    fill("input-twitch-id", "42");
    fill("input-user-login", "pyro");
    fill("input-display-name", "Pyro");
    fireEvent.click(screen.getByTestId("button-create"));

    // Текст дублируют инлайн-ошибка и тост.
    expect(
      (await screen.findAllByText("Такой пользователь уже есть")).length
    ).toBeGreaterThan(0);
  });

  it("показывает текст исключения при сетевой ошибке", async () => {
    api.create.mockRejectedValue(new Error("50x: сервис лежит"));
    renderPage();

    fill("input-twitch-id", "42");
    fill("input-user-login", "pyro");
    fill("input-display-name", "Pyro");
    fireEvent.click(screen.getByTestId("button-create"));

    expect(
      (await screen.findAllByText("50x: сервис лежит")).length
    ).toBeGreaterThan(0);
  });

  it("превью отражает вводимые имя и логин", () => {
    renderPage();

    fill("input-user-login", "pyro");
    fill("input-display-name", "Pyro");

    expect(screen.getByText("Pyro")).toBeTruthy();
    expect(screen.getByText("@pyro")).toBeTruthy();
  });

  it("кнопка «назад» уходит к списку пользователей", async () => {
    renderPage();

    fireEvent.click(screen.getByTestId("button-back"));

    expect(await screen.findByText("Список пользователей")).toBeTruthy();
  });

  it("превью аватара отражает введённый profileImageUrl", () => {
    renderPage();

    fill("input-profile-image-url", "https://example.test/pyro.png");

    const avatar = screen.getByTestId("avatar-preview");
    expect(avatar.querySelector("img")).toHaveAttribute(
      "src",
      "https://example.test/pyro.png"
    );
  });

  it("создаёт с алиасом, VIP и блок-листом в payload", async () => {
    renderPage();

    fill("input-twitch-id", "42");
    fill("input-user-login", "pyro");
    fill("input-display-name", "Pyro");
    fill("input-profile-image-url", "https://example.test/pyro.png");
    fill("input-alias-nickname", "Пиро");
    fireEvent.click(screen.getByTestId("checkbox-is-vip"));
    fireEvent.click(screen.getByTestId("checkbox-is-blocked"));

    fireEvent.click(screen.getByTestId("button-create"));

    await waitFor(() => {
      expect(api.create).toHaveBeenCalledWith({
        twitchId: "42",
        userLogin: "pyro",
        displayName: "Pyro",
        profileImageUrl: "https://example.test/pyro.png",
        chatColor: undefined,
        isModerator: false,
        isVip: true,
        isInBlockList: true,
        aliasNickname: "Пиро",
      });
    });
  });
});
