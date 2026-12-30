/* eslint-disable unicorn/no-null -- data из API приходит как null */
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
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

const mediaAlertsApi = vi.hoisted(() => ({
  alertsMediaAlertsCreate: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/MediaInfoApi", () => ({
  MediaInfoApi: class {
    mediaInfoApiDetail = api.detail;
    mediaInfoApiUpdate = api.update;
    mediaInfoApiDelete = api.remove;
  },
}));

vi.mock("@/shared/api/http-clients/MediaAlerts", () => ({
  MediaAlerts: class {
    alertsMediaAlertsCreate = mediaAlertsApi.alertsMediaAlertsCreate;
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

beforeEach(() => {
  mediaAlertsApi.alertsMediaAlertsCreate.mockReset();
  mediaAlertsApi.alertsMediaAlertsCreate.mockResolvedValue(undefined);
});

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

  it("при отсутствии поля голосовой активации в payload считает его включённым", async () => {
    const storedWithoutField = {
      ...stored,
      metaInfo: { ...stored.metaInfo },
    };
    delete (
      storedWithoutField.metaInfo as Partial<typeof storedWithoutField.metaInfo>
    ).isVoiceActivationEnabled;
    api.detail.mockResolvedValue({
      data: { success: true, data: storedWithoutField },
    });
    const user = userEvent.setup();
    renderPage();

    await screen.findByTestId("input-display-name");
    expect(
      screen.getByTestId("switch-voice-activation-enabled")
    ).toHaveAttribute("aria-checked", "true");

    await user.click(screen.getByRole("button", { name: "Сохранить" }));
    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
    const payload = api.update.mock.calls[0]![1] as { AlertJson: string };
    expect(
      JSON.parse(payload.AlertJson).metaInfo.isVoiceActivationEnabled
    ).toBe(true);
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

describe("MediaInfoEditPage (навигация, файл, reward, ошибки)", () => {
  const renderWithListRoute = () =>
    render(
      <Providers>
        <MemoryRouter initialEntries={["/media-info/edit/media-1"]}>
          <Routes>
            <Route
              path="/media-info/edit/:id"
              element={<MediaInfoEditPage />}
            />
            <Route path="/media-info" element={<div>Список медиа</div>} />
          </Routes>
        </MemoryRouter>
      </Providers>
    );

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
    vi.unstubAllGlobals();
  });

  it("кнопки «Назад» и «К списку» ведут на страницу списка", async () => {
    const user = userEvent.setup();
    const first = renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-back"));
    expect(await screen.findByText("Список медиа")).toBeTruthy();
    first.unmount();

    renderWithListRoute();
    await screen.findByTestId("input-display-name");
    await user.click(screen.getByTestId("button-cancel-edit"));
    expect(await screen.findByText("Список медиа")).toBeTruthy();
  });

  it("генерация reward id заполняет поле UUID-ом, очистка сбрасывает стоимость", async () => {
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-new-reward"));
    const rewardInput = screen.getByTestId(
      "input-reward-id"
    ) as HTMLInputElement;
    expect(rewardInput.value).toMatch(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
    );

    await user.type(screen.getByTestId("input-points-cost"), "5");
    await user.click(screen.getByRole("button", { name: "Очистить привязку" }));

    await waitFor(() => {
      expect(
        (screen.getByTestId("input-reward-id") as HTMLInputElement).value
      ).toBe("");
    });
    expect(screen.getByTestId("input-points-cost")).toHaveValue("0");
    expect(screen.getByText("Награда не привязана")).toBeTruthy();
  });

  it("выбранный файл без пути блокирует сохранение, с путём — уходит в update", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("URL", {
      ...URL,
      createObjectURL: vi.fn(() => "blob:chosen-file"),
      revokeObjectURL: vi.fn(),
    });
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    const file = new File(["data"], "sound.mp3", { type: "audio/mpeg" });
    fireEvent.change(screen.getByTestId("input-file-upload"), {
      target: { files: [file] },
    });

    await user.clear(screen.getByTestId("input-file-path"));
    await user.click(screen.getByTestId("button-save"));

    expect(
      await screen.findByText("Ошибка: Укажи путь к файлу перед сохранением")
    ).toBeTruthy();
    expect(api.update).not.toHaveBeenCalled();

    await user.type(
      screen.getByTestId("input-file-path"),
      "/Alerts/uploaded_mems/sound.mp3"
    );
    await user.click(screen.getByTestId("button-save-footer"));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
    const payload = api.update.mock.calls[0]![1] as { File: File };
    expect(payload.File).toBe(file);
  });

  it("падение update показывает текст ошибки, закрытие alert её убирает", async () => {
    api.update.mockRejectedValue(new Error("Сервис лежит"));
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-save"));
    const alert = await screen.findByTestId("error-alert");
    expect(alert).toHaveTextContent("Ошибка: Сервис лежит");

    await user.click(alert.querySelector("button") as HTMLElement);
    await waitFor(() => {
      expect(screen.queryByTestId("error-alert")).toBeNull();
    });
  });

  it("success-alert можно закрыть", async () => {
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-save"));
    const alert = await screen.findByTestId("success-alert");
    expect(alert).toHaveTextContent("Изменения сохранены");

    await user.click(alert.querySelector("button") as HTMLElement);
    await waitFor(() => {
      expect(screen.queryByTestId("success-alert")).toBeNull();
    });
  });

  it("отказ удаления и падение удаления показывают ошибку", async () => {
    const user = userEvent.setup();
    const confirmMock = vi.spyOn(globalThis, "confirm").mockReturnValue(true);
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    api.remove.mockResolvedValueOnce({
      data: { success: false, message: "Нельзя удалить" },
    });
    await user.click(screen.getByTestId("button-delete"));
    expect(await screen.findByText("Ошибка: Нельзя удалить")).toBeTruthy();

    api.remove.mockRejectedValueOnce(new Error("Удаление упало"));
    await user.click(screen.getByTestId("button-delete"));
    expect(await screen.findByText("Ошибка: Удаление упало")).toBeTruthy();
    confirmMock.mockRestore();
  });

  it("detail с success=false показывает «не найдено»", async () => {
    api.detail.mockResolvedValue({
      data: { success: false, message: "Нет такой записи" },
    });

    renderWithListRoute();

    expect(
      await screen.findByRole("heading", { name: "Алерт не найден", level: 2 })
    ).toBeTruthy();
  });

  it("правки триггера и текста уходят в payload сохранения", async () => {
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.type(screen.getByTestId("input-trigger-word"), "!");
    await user.type(screen.getByTestId("input-alert-text"), "Привет");
    await user.click(screen.getByTestId("button-save"));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
    const payload = api.update.mock.calls[0]![1] as { AlertJson: string };
    const parsed = JSON.parse(payload.AlertJson) as {
      textInfo: { triggerWord: string; text: string };
    };
    expect(parsed.textInfo.triggerWord).toContain("!");
    expect(parsed.textInfo.text).toContain("Привет");
  });
});

describe("MediaInfoEditPage (запуск алерта)", () => {
  const mediaWithPath = createDefaultMediaInfo({
    id: "media-1",
    metaInfo: {
      ...createDefaultMediaInfo().metaInfo,
      displayName: "Сохранённый алерт",
    },
    fileInfo: {
      ...createDefaultMediaInfo().fileInfo,
      fileName: "alert.png",
      filePath: "/Alerts/uploaded_mems/alert.png",
    },
  });

  beforeEach(() => {
    api.detail.mockReset();
    api.detail.mockResolvedValue({
      data: { success: true, data: mediaWithPath },
    });
    api.update.mockReset();
    api.update.mockResolvedValue({
      data: { success: true, result: mediaWithPath },
    });
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("отправляет текущее состояние формы с несохранёнными правками и не меняет форму", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.clear(screen.getByTestId("input-display-name"));
    await user.type(screen.getByTestId("input-display-name"), "Новое имя");
    await user.type(screen.getByTestId("input-alert-text"), "Привет");
    await user.click(screen.getByTestId("button-launch-alert"));

    await waitFor(() => {
      expect(mediaAlertsApi.alertsMediaAlertsCreate).toHaveBeenCalledTimes(1);
    });
    const payload = mediaAlertsApi.alertsMediaAlertsCreate.mock
      .calls[0]![0] as {
      metaInfo: { displayName: string };
      textInfo: { text: string };
    };
    expect(payload.metaInfo.displayName).toBe("Новое имя");
    expect(payload.textInfo.text).toBe("Привет");
    expect(
      await screen.findByText("Алерт отправлен в /pyroalerts")
    ).toBeTruthy();
    expect(screen.getByTestId("input-display-name")).toHaveValue("Новое имя");
    expect(screen.getByTestId("input-alert-text")).toHaveValue("Привет");
    expect(api.update).not.toHaveBeenCalled();
  });

  it("блокирует запуск, пока выбран новый несохранённый файл", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("URL", {
      ...URL,
      createObjectURL: vi.fn(() => "blob:chosen-file"),
      revokeObjectURL: vi.fn(),
    });
    renderPage();
    await screen.findByTestId("input-display-name");

    const file = new File(["data"], "sound.mp3", { type: "audio/mpeg" });
    fireEvent.change(screen.getByTestId("input-file-upload"), {
      target: { files: [file] },
    });
    await user.click(screen.getByTestId("button-launch-alert"));

    expect(
      await screen.findByText(
        "Ошибка: Сначала сохраните изменения: новый файл ещё не загружен на сервер"
      )
    ).toBeTruthy();
    expect(mediaAlertsApi.alertsMediaAlertsCreate).not.toHaveBeenCalled();
  });

  it("блокирует запуск без пути к файлу", async () => {
    api.detail.mockResolvedValue({
      data: {
        success: true,
        data: createDefaultMediaInfo({
          id: "media-1",
          metaInfo: {
            ...createDefaultMediaInfo().metaInfo,
            displayName: "Без пути",
          },
          fileInfo: {
            ...createDefaultMediaInfo().fileInfo,
            fileName: "",
            filePath: "  ",
          },
        }),
      },
    });
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-launch-alert"));

    expect(
      await screen.findByText("Ошибка: У медиа не указан путь к файлу")
    ).toBeTruthy();
    expect(mediaAlertsApi.alertsMediaAlertsCreate).not.toHaveBeenCalled();
  });

  it("ошибка отправки показывается в inline alert", async () => {
    mediaAlertsApi.alertsMediaAlertsCreate.mockRejectedValueOnce(
      new Error("Сервис недоступен")
    );
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-launch-alert"));

    expect(await screen.findByText("Ошибка: Сервис недоступен")).toBeTruthy();
  });

  it("во время отправки кнопка заблокирована и показывает загрузку", async () => {
    const pending = Promise.withResolvers<void>();
    mediaAlertsApi.alertsMediaAlertsCreate.mockReturnValueOnce(pending.promise);
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    const button = screen.getByTestId("button-launch-alert");
    await user.click(button);

    await waitFor(() => expect(button).toBeDisabled());
    expect(button.className).toContain("ant-btn-loading");
    pending.resolve();
    await waitFor(() => expect(button).not.toBeDisabled());
  });

  it("предпросмотр показывает имя файла, если displayName пустой", async () => {
    api.detail.mockResolvedValue({
      data: {
        success: true,
        data: createDefaultMediaInfo({
          id: "media-1",
          metaInfo: {
            ...createDefaultMediaInfo().metaInfo,
            displayName: " ".repeat(3),
          },
          fileInfo: {
            ...createDefaultMediaInfo().fileInfo,
            fileName: "",
            filePath: String.raw`Alerts\dante\dante.webm`,
          },
        }),
      },
    });
    renderPage();

    expect(
      await screen.findByRole("heading", { name: "dante.webm", level: 2 })
    ).toBeTruthy();
  });
});
