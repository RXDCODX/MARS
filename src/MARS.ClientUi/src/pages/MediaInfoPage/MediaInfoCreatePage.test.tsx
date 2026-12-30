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
    expect(
      screen.queryByRole("button", { name: "Запустить алерт" })
    ).toBeNull();
  });

  it("заголовок предпросмотра берёт имя файла из пути, если displayName пустой", async () => {
    const user = userEvent.setup();
    renderPage();

    await user.type(
      screen.getByTestId("input-file-path"),
      String.raw`Alerts\dante\dante.webm`
    );
    await user.clear(screen.getByTestId("input-display-name"));

    expect(
      await screen.findByRole("heading", { name: "dante.webm", level: 2 })
    ).toBeTruthy();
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

  const previewCard = () =>
    document.querySelector(".preview-card") as HTMLElement;

  const selectUpload = (name: string, type: string) => {
    const file = new File(["content"], name, { type });
    fireEvent.change(screen.getByTestId("input-file-upload"), {
      target: { files: [file] },
    });
    return file;
  };

  it("предпросмотр аудио при выборе mp3-файла", () => {
    renderPage();
    selectUpload("sound.mp3", "audio/mpeg");

    const audio = previewCard().querySelector("audio.preview-audio");
    expect(audio).toHaveAttribute("src", "blob:preview");
    expect(previewCard().textContent).not.toContain(
      "Нет аудио для предпросмотра"
    );
  });

  it("предпросмотр видео при выборе mp4-файла", () => {
    renderPage();
    selectUpload("clip.mp4", "video/mp4");

    const video = previewCard().querySelector("video.preview-video");
    expect(video).toHaveAttribute("src", "blob:preview");
    expect(previewCard().textContent).not.toContain(
      "Нет видео для предпросмотра"
    );
  });

  it("неподдерживаемый формат предпросмотра для .tgs", () => {
    renderPage();
    selectUpload("sticker.tgs", "application/octet-stream");

    expect(previewCard().textContent).toContain("Неподдерживаемый формат");
    expect(previewCard().querySelector("img")).toBeNull();
    expect(previewCard().querySelector("audio")).toBeNull();
    expect(previewCard().querySelector("video")).toBeNull();
  });

  // Клавиатурный выбор типа в rc-select: клик по combobox, ArrowDown с
  // явным keyCode, Enter (см. MediaInfoFormSections.test.tsx).
  const pickTypeByKeyboard = async (
    user: ReturnType<typeof userEvent.setup>,
    arrowDowns: number
  ) => {
    const wrapper = screen.getByTestId("select-file-type");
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

  it("пустой аудиот-превью при типе Audio без файла", async () => {
    const user = userEvent.setup();
    renderPage();

    // Порядок типов: Image(0) / Audio(1) / Video(2) / Gif(3).
    await pickTypeByKeyboard(user, 1);

    await waitFor(() => {
      expect(previewCard().textContent).toContain(
        "Нет аудио для предпросмотра"
      );
    });
  });

  it("пустой видеопревью при типе Video без файла", async () => {
    const user = userEvent.setup();
    renderPage();

    await pickTypeByKeyboard(user, 2);

    await waitFor(() => {
      expect(previewCard().textContent).toContain(
        "Нет видео для предпросмотра"
      );
    });
  });

  it("повторный выбор файла отзывает предыдущий preview URL", () => {
    let counter = 0;
    vi.mocked(URL.createObjectURL).mockImplementation(() => {
      counter += 1;
      return `blob:preview-${counter}`;
    });
    const revoke = vi.mocked(URL.revokeObjectURL);
    revoke.mockClear();

    renderPage();
    selectUpload("first.png", "image/png");
    expect(previewCard().querySelector("img")).toHaveAttribute(
      "src",
      "blob:preview-1"
    );

    selectUpload("second.png", "image/png");

    expect(revoke).toHaveBeenCalledWith("blob:preview-1");
    expect(previewCard().querySelector("img")).toHaveAttribute(
      "src",
      "blob:preview-2"
    );
    expect(screen.getByTestId("input-file-name")).toHaveValue("second.png");
  });

  it("выброс Error при создании показывает его сообщение", async () => {
    api.create.mockRejectedValue(new Error("Сеть упала"));
    const user = userEvent.setup();
    renderPage();

    await user.click(screen.getByRole("button", { name: "Создать запись" }));

    expect(await screen.findByText("Ошибка: Сеть упала")).toBeTruthy();
  });

  it("выброс не-Error при создании показывает запасной текст", async () => {
    api.create.mockRejectedValue("простая строка");
    const user = userEvent.setup();
    renderPage();

    await user.click(screen.getByRole("button", { name: "Создать запись" }));

    expect(
      await screen.findByText("Ошибка: Не удалось создать медиа")
    ).toBeTruthy();
  });
});
