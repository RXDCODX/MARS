/* eslint-disable unicorn/filename-case, unicorn/no-null -- имя файла повторяет компонент; data из API приходит как null */
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { createDefaultMediaInfo } from "./mediaInfoPageHelpers";

const api = vi.hoisted(() => ({
  detail: vi.fn(),
  update: vi.fn(),
  remove: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/MediaInfoApi", () => ({
  MediaInfoApi: class {
    mediaInfoApiDetail = api.detail;
    mediaInfoApiUpdate = api.update;
    mediaInfoApiDelete = api.remove;
  },
}));

import { MediaInfoEditPage } from "./MediaInfoEditPage";

const stored = createDefaultMediaInfo({
  id: "media-1",
  metaInfo: {
    ...createDefaultMediaInfo().metaInfo,
    displayName: "Сохранённый алерт",
  },
});

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter initialEntries={["/media-info/edit/media-1"]}>
        <Routes>
          <Route path="/media-info/edit/:id" element={<MediaInfoEditPage />} />
        </Routes>
      </MemoryRouter>
    </Providers>
  );

describe("MediaInfoEditPage", () => {
  beforeEach(() => {
    api.detail.mockReset();
    api.detail.mockResolvedValue({
      data: { success: true, data: stored },
    });
    api.update.mockReset();
    api.update.mockResolvedValue({
      data: { success: true, result: { ...stored, metaInfo: stored.metaInfo } },
    });
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("показывает загрузку, затем заполненную карточку", async () => {
    renderPage();

    expect(screen.getByText("Загружаем карточку алерта...")).toBeTruthy();

    expect(
      await screen.findByRole("heading", {
        name: "Карточка медиа-алерта",
        level: 1,
      })
    ).toBeTruthy();
    expect(screen.getByTestId("input-display-name")).toHaveValue(
      "Сохранённый алерт"
    );
    expect(api.detail).toHaveBeenCalledWith("media-1");
  });

  it("сохраняет изменения и показывает подтверждение", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.clear(screen.getByTestId("input-display-name"));
    await user.type(screen.getByTestId("input-display-name"), "Новое имя");
    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
    expect(api.update.mock.calls[0]![0]).toBe("media-1");
    const payload = api.update.mock.calls[0]![1] as { AlertJson: string };
    expect(JSON.parse(payload.AlertJson).metaInfo.displayName).toBe(
      "Новое имя"
    );
    expect(await screen.findByText("Изменения сохранены")).toBeTruthy();
  });

  it("показывает ошибку сохранения", async () => {
    api.update.mockResolvedValue({
      data: { success: false, errorMessage: "Запись заблокирована" },
    });
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(
      await screen.findByText("Ошибка: Запись заблокирована")
    ).toBeTruthy();
  });

  it("удаляет запись только после подтверждения", async () => {
    const confirmMock = vi.spyOn(globalThis, "confirm");
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    confirmMock.mockReturnValueOnce(false);
    await user.click(screen.getByRole("button", { name: "Удалить" }));
    expect(api.remove).not.toHaveBeenCalled();

    confirmMock.mockReturnValueOnce(true);
    await user.click(screen.getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("media-1");
    });
  });

  it("показывает «не найдено», если сервис вернул пустую запись", async () => {
    api.detail.mockResolvedValue({ data: { success: true, data: null } });

    renderPage();

    expect(
      await screen.findByRole("heading", { name: "Алерт не найден", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Вернуться к списку" })
    ).toBeTruthy();
  });

  it("показывает ошибку загрузки, если запрос упал", async () => {
    api.detail.mockRejectedValue(new Error("Gateway недоступен"));

    renderPage();

    expect(
      await screen.findByRole("heading", { name: "Алерт не найден", level: 2 })
    ).toBeTruthy();
    expect(api.detail).toHaveBeenCalled();
  });
});
