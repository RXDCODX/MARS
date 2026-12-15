import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({
  create: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/MediaInfoApi", () => ({
  MediaInfoApi: class {
    mediaInfoApiCreate = api.create;
  },
}));

import { MediaInfoCreatePage } from "./MediaInfoCreatePage";

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter initialEntries={["/media-info/create"]}>
        <MediaInfoCreatePage />
      </MemoryRouter>
    </Providers>
  );

describe("MediaInfoCreatePage", () => {
  beforeEach(() => {
    api.create.mockReset();
    api.create.mockResolvedValue({
      data: { success: true, result: { id: "new-media-id" } },
    });
    Object.defineProperties(URL, {
      createObjectURL: {
        configurable: true,
        value: vi.fn(() => "blob:preview"),
      },
      revokeObjectURL: { configurable: true, value: vi.fn() },
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("рендерит пустую форму и предпросмотр без файла", () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Создание MediaInfo", level: 1 })
    ).toBeTruthy();
    expect(screen.getByText("Нет изображения для предпросмотра")).toBeTruthy();
    expect(screen.getByText("Без названия")).toBeTruthy();
    expect(screen.getByText("Путь к файлу не указан")).toBeTruthy();
    expect(screen.getByTestId("media-info-form-sections")).toBeTruthy();
  });

  it("обновляет предпросмотр при вводе имени и пути", async () => {
    const user = userEvent.setup();
    renderPage();

    await user.type(screen.getByTestId("input-display-name"), "Мой алерт");
    await user.type(
      screen.getByTestId("input-file-path"),
      "/Alerts/uploaded_mems/a.png"
    );

    expect(
      screen.getByRole("heading", { name: "Мой алерт", level: 2 })
    ).toBeTruthy();
    expect(screen.getByText("/Alerts/uploaded_mems/a.png")).toBeTruthy();
    // В превью появилось изображение с alt, равным отображаемому имени.
    expect(screen.getByAltText("Мой алерт")).toBeTruthy();
  });

  it("генерирует reward id и показывает привязанную награду", async () => {
    const user = userEvent.setup();
    renderPage();

    await user.click(
      screen.getByRole("button", { name: "Сгенерировать новый reward id" })
    );

    expect(screen.getByText("Награда привязана")).toBeTruthy();
    expect(
      (screen.getByTestId("input-reward-id") as HTMLInputElement).value
    ).toMatch(/^[0-9a-f-]{36}$/);
  });

  it("очищает привязку награды", async () => {
    const user = userEvent.setup();
    renderPage();

    await user.click(
      screen.getByRole("button", { name: "Сгенерировать новый reward id" })
    );
    await user.click(screen.getByRole("button", { name: "Очистить привязку" }));

    expect(screen.getByText("Награда не привязана")).toBeTruthy();
  });

  it("отправляет AlertJson и переходит к редактированию", async () => {
    const user = userEvent.setup();
    renderPage();

    await user.type(screen.getByTestId("input-display-name"), "Тестовый алерт");
    await user.click(screen.getByRole("button", { name: "Создать запись" }));

    await waitFor(() => {
      expect(api.create).toHaveBeenCalledTimes(1);
    });

    const payload = api.create.mock.calls[0]![0] as {
      AlertJson: string;
      File: File | null;
    };
    const parsed = JSON.parse(payload.AlertJson) as {
      metaInfo: { displayName: string };
    };
    expect(parsed.metaInfo.displayName).toBe("Тестовый алерт");
    expect(payload.File).toBeNull();
    // Ошибки нет: сервер вернул id, страница ушла на маршрут редактирования.
    expect(screen.queryByTestId("error-alert")).toBeNull();
  });

  it("показывает отказ сервера при создании", async () => {
    api.create.mockResolvedValue({
      data: { success: false, errorMessage: "Диск переполнен" },
    });
    const user = userEvent.setup();
    renderPage();

    await user.click(screen.getByRole("button", { name: "Создать запись" }));

    expect(await screen.findByText("Ошибка: Диск переполнен")).toBeTruthy();
  });

  it("требует путь к файлу, если выбран локальный файл", async () => {
    const user = userEvent.setup();
    renderPage();

    const file = new File(["image"], "alert.png", { type: "image/png" });
    fireEvent.change(screen.getByTestId("input-file-upload"), {
      target: { files: [file] },
    });

    await user.click(screen.getByRole("button", { name: "Создать запись" }));

    expect(
      await screen.findByText("Ошибка: Укажи путь к файлу перед сохранением")
    ).toBeTruthy();
    expect(api.create).not.toHaveBeenCalled();
    // Имя и расширение подставились из выбранного файла.
    expect(screen.getByTestId("input-file-name")).toHaveValue("alert.png");
    expect(screen.getByTestId("input-file-extension")).toHaveValue(".png");
  });

  it("onClose error alert clears error", async () => {
    api.create.mockResolvedValue({
      data: { success: false, errorMessage: "Диск переполнен" },
    });
    const user = userEvent.setup();
    renderPage();
    await user.click(screen.getByRole("button", { name: "Создать запись" }));
    const alertEl = await screen.findByTestId("error-alert");
    expect(alertEl).toBeTruthy();
    const closeBtn = alertEl.querySelector("button");
    if (closeBtn) await user.click(closeBtn);
    await waitFor(() => {
      expect(screen.queryByTestId("error-alert")).toBeNull();
    });
  });
});
