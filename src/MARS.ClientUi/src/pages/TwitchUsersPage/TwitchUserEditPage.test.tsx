/* eslint-disable unicorn/no-null -- API-ответы с отсутствующими полями */
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({
  detail: vi.fn(),
  update: vi.fn(),
  remove: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: class {
    twitchUsersDetail = api.detail;
    twitchUsersUpdate = api.update;
    twitchUsersDelete = api.remove;
  },
}));

import TwitchUserEditPage from "./TwitchUserEditPage";

const twitchUser = {
  twitchId: "42",
  userLogin: "pyro",
  displayName: "Pyro",
  profileImageUrl: null,
  chatColor: "#00FF00",
  aliasNickname: "пиро",
  isModerator: true,
  isVip: false,
  isInBlockList: false,
  isBroadcaster: true,
};

const renderPage = (path = "/twitch-users/edit/42") =>
  render(
    <Providers>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route
            path="/twitch-users/edit/:id"
            element={<TwitchUserEditPage />}
          />
          <Route path="/twitch-users/edit" element={<TwitchUserEditPage />} />
          <Route
            path="/twitch-users"
            element={<div>Список пользователей</div>}
          />
        </Routes>
      </MemoryRouter>
    </Providers>
  );

describe("TwitchUserEditPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.detail.mockResolvedValue({ data: { success: true, data: twitchUser } });
    api.update.mockResolvedValue({ data: { success: true, data: twitchUser } });
    api.remove.mockResolvedValue({ data: { success: true, data: null } });
  });

  it("показывает спиннер загрузки, затем заполненную форму", async () => {
    api.detail.mockReturnValue(new Promise(() => {}));
    renderPage();

    expect(screen.getByTestId("loading-spinner")).toBeTruthy();
    expect(screen.getByText("Загрузка пользователя...")).toBeTruthy();
  });

  it("загружает пользователя в поля и показывает теги ролей", async () => {
    renderPage();

    expect(await screen.findByTestId("input-user-login")).toHaveValue("pyro");
    expect(screen.getByTestId("input-display-name")).toHaveValue("Pyro");
    expect(screen.getByTestId("input-twitch-id")).toHaveValue("42");
    expect(screen.getByTestId("input-twitch-id")).toBeDisabled();
    expect(screen.getByTestId("input-alias-nickname")).toHaveValue("пиро");
    expect(screen.getByTestId("checkbox-is-moderator")).toBeChecked();
    expect(screen.getByText("Broadcaster")).toBeTruthy();
    expect(screen.getByText("Mod")).toBeTruthy();
    expect(api.detail).toHaveBeenCalledWith("42");
  });

  it("сохраняет изменения с payload и уходит к списку", async () => {
    renderPage();
    await screen.findByTestId("input-user-login");

    fireEvent.change(screen.getByTestId("input-display-name"), {
      target: { value: "  Pyro New  " },
    });
    fireEvent.change(screen.getByTestId("input-profile-image-url"), {
      target: { value: "" },
    });
    fireEvent.click(screen.getByTestId("checkbox-is-vip"));

    fireEvent.click(screen.getByTestId("button-save"));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith("42", {
        userLogin: "pyro",
        displayName: "Pyro New",
        profileImageUrl: undefined,
        chatColor: "#00FF00",
        isModerator: true,
        isVip: true,
        isInBlockList: false,
        aliasNickname: "пиро",
      });
    });
    expect(await screen.findByText("Список пользователей")).toBeTruthy();
  });

  it("показывает ошибку сохранения при success=false", async () => {
    api.update.mockResolvedValue({
      data: { success: false, message: "Логин занят" },
    });
    renderPage();
    await screen.findByTestId("input-user-login");

    fireEvent.click(screen.getByTestId("button-save"));

    // Текст дублируют инлайн-ошибка и тост.
    expect((await screen.findAllByText("Логин занят")).length).toBeGreaterThan(
      0
    );
  });

  it("удаляет пользователя и уходит к списку", async () => {
    renderPage();
    await screen.findByTestId("input-user-login");

    fireEvent.click(screen.getByTestId("button-delete"));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("42");
    });
    expect(await screen.findByText("Список пользователей")).toBeTruthy();
  });

  it("показывает экран ошибки, если пользователь не найден", async () => {
    api.detail.mockResolvedValue({
      data: { success: false, message: "Пользователь не найден" },
    });
    renderPage();

    expect(await screen.findByTestId("error-message")).toBeTruthy();
    expect(screen.getByText("Пользователь не найден")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Вернуться к списку" })
    ).toBeTruthy();
  });

  it("показывает ошибку, если id не передан в роут", async () => {
    renderPage("/twitch-users/edit");

    expect(await screen.findByTestId("error-message")).toBeTruthy();
    expect(
      screen.getByText("Не указан идентификатор пользователя")
    ).toBeTruthy();
    expect(api.detail).not.toHaveBeenCalled();
  });

  it("меняет поля логина, цвета и алиаса и чекбоксы ролей в payload", async () => {
    renderPage();
    await screen.findByTestId("input-user-login");

    fireEvent.change(screen.getByTestId("input-user-login"), {
      target: { value: " pyro2 " },
    });
    fireEvent.change(screen.getByTestId("input-chat-color"), {
      target: { value: "#FF0000" },
    });
    fireEvent.change(screen.getByTestId("input-alias-nickname"), {
      target: { value: "   " },
    });
    fireEvent.click(screen.getByTestId("checkbox-is-moderator"));
    fireEvent.click(screen.getByTestId("checkbox-is-blocked"));

    fireEvent.click(screen.getByTestId("button-save"));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith(
        "42",
        expect.objectContaining({
          userLogin: "pyro2",
          chatColor: "#FF0000",
          aliasNickname: undefined,
          isModerator: false,
          isInBlockList: true,
        })
      );
    });
  });

  it("кнопка назад уходит к списку", async () => {
    renderPage();
    await screen.findByTestId("input-user-login");
    fireEvent.click(screen.getByTestId("button-back"));
    expect(await screen.findByText("Список пользователей")).toBeTruthy();
  });

  it("кнопка возврата на экране ошибки уходит к списку", async () => {
    api.detail.mockResolvedValue({
      data: { success: false, message: "Пользователь не найден" },
    });
    renderPage();
    await screen.findByTestId("error-message");
    fireEvent.click(screen.getByRole("button", { name: "Вернуться к списку" }));
    expect(await screen.findByText("Список пользователей")).toBeTruthy();
  });

  it("исключение сохранения показывает ошибку", async () => {
    api.update.mockRejectedValue(new Error("network down"));
    renderPage();
    await screen.findByTestId("input-user-login");
    fireEvent.click(screen.getByTestId("button-save"));
    expect((await screen.findAllByText("network down")).length).toBeGreaterThan(
      0
    );
  });

  it("исключение удаления показывает ошибку", async () => {
    api.remove.mockRejectedValue(new Error("delete failed"));
    renderPage();
    await screen.findByTestId("input-user-login");
    fireEvent.click(screen.getByTestId("button-delete"));
    expect(
      (await screen.findAllByText("delete failed")).length
    ).toBeGreaterThan(0);
  });
});
