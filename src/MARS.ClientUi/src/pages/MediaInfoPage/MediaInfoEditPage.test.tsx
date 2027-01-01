/* eslint-disable unicorn/no-null -- data из API приходит как null */
import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { message, notification } from "antd";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { createDefaultMediaInfo } from "./mediaInfoPageHelpers";
import { mediaInfoSectionLinks } from "./mediaInfoSections";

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
  fileInfo: {
    ...createDefaultMediaInfo().fileInfo,
    fileName: "alert.png",
    extension: ".png",
    filePath: "/Alerts/uploaded_mems/alert.png",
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

const renderWithListRoute = () =>
  render(
    <Providers>
      <MemoryRouter initialEntries={["/media-info/edit/media-1"]}>
        <Routes>
          <Route path="/media-info/edit/:id" element={<MediaInfoEditPage />} />
          <Route path="/media-info" element={<div>Список медиа</div>} />
        </Routes>
      </MemoryRouter>
    </Providers>
  );

const dialogWithTitle = async (title: string) =>
  await screen.findByRole("dialog", { name: title });

beforeEach(() => {
  mediaAlertsApi.alertsMediaAlertsCreate.mockReset();
  mediaAlertsApi.alertsMediaAlertsCreate.mockResolvedValue(undefined);
});

afterEach(() => {
  message.destroy();
  notification.destroy();
});

describe("MediaInfoEditPage", () => {
  beforeEach(() => {
    api.detail.mockReset();
    api.detail.mockResolvedValue({
      data: { success: true, data: stored },
    });
    api.update.mockReset();
    api.update.mockResolvedValue({
      data: { success: true, result: stored },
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
    const success = await screen.findByText("Изменения сохранены");
    expect(success).toHaveAttribute("role", "status");
  });

  it("показывает ошибку сохранения уведомлением", async () => {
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

  it("показывает уведомление, если запрос сохранения упал", async () => {
    api.update.mockRejectedValue(new Error("Сервис лежит"));
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(await screen.findByText("Ошибка: Сервис лежит")).toBeTruthy();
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

describe("MediaInfoEditPage (макет, навигация, дубли)", () => {
  beforeEach(() => {
    api.detail.mockReset();
    api.detail.mockResolvedValue({
      data: { success: true, data: stored },
    });
    api.update.mockReset();
    api.update.mockResolvedValue({
      data: { success: true, result: stored },
    });
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("«К списку» ведёт на страницу списка, если правок нет", async () => {
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-back"));
    expect(await screen.findByText("Список медиа")).toBeTruthy();
  });

  it("оставляет по одному источнику каждого действия и предпросмотра", async () => {
    renderPage();
    await screen.findByTestId("input-display-name");

    expect(screen.queryByTestId("button-save-footer")).toBeNull();
    expect(screen.queryByTestId("button-cancel-edit")).toBeNull();
    expect(screen.queryByTestId("input-preview-format")).toBeNull();
    expect(screen.getAllByRole("button", { name: "Сохранить" })).toHaveLength(
      1
    );
    expect(
      screen.getByRole("button", { name: "Сгенерировать новый reward id" })
    ).toBeTruthy();
    expect(document.querySelectorAll(".preview-card")).toHaveLength(1);
    expect(document.querySelector(".meta-chip")).toBeNull();
    expect(screen.queryByText("Формат preview")).toBeNull();
  });

  it("кнопки действий собраны в липкой панели", async () => {
    renderPage();
    await screen.findByTestId("input-display-name");

    const bar = screen.getByRole("region", { name: "Действия с медиа" });
    expect(within(bar).getByTestId("button-back")).toBeTruthy();
    expect(within(bar).getByTestId("button-delete")).toBeTruthy();
    expect(within(bar).getByTestId("button-launch-alert")).toBeTruthy();
    expect(within(bar).getByTestId("button-save")).toBeTruthy();
    expect(within(bar).queryByText("Назад")).toBeNull();
  });

  it("оглавление ссылается на все секции формы", async () => {
    renderPage();
    await screen.findByTestId("input-display-name");

    const nav = screen.getByRole("navigation", { name: "Разделы формы" });
    for (const link of mediaInfoSectionLinks) {
      expect(
        within(nav).getByRole("link", { name: link.label })
      ).toHaveAttribute("href", `#${link.id}`);
      expect(document.querySelector(`#${link.id}`)).toBeTruthy();
    }
  });

  it("skip-link ведёт к форме", async () => {
    renderPage();
    await screen.findByTestId("input-display-name");

    const skip = screen.getByRole("link", { name: "Перейти к форме" });
    expect(skip).toHaveAttribute("href", "#media-info-section-basic");
    const target = document.querySelector("#media-info-section-basic");
    expect(target).toHaveAttribute("tabindex", "-1");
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

  it("выбранный файл без пути блокирует сохранение inline-ошибкой", async () => {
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

    const pathInput = screen.getByTestId("input-file-path");
    await user.clear(pathInput);
    await user.click(screen.getByTestId("button-save"));

    const error = await screen.findByText("Укажи путь к файлу");
    expect(error).toHaveAttribute("id", "input-file-path-error");
    expect(pathInput).toHaveAttribute("aria-invalid", "true");
    expect(pathInput).toHaveAttribute(
      "aria-describedby",
      "input-file-path-error"
    );
    expect(document.activeElement).toBe(pathInput);
    expect(api.update).not.toHaveBeenCalled();

    await user.type(
      screen.getByTestId("input-file-path"),
      "/Alerts/uploaded_mems/sound.mp3"
    );
    await waitFor(() => {
      expect(screen.queryByText("Укажи путь к файлу")).toBeNull();
    });
    await user.click(screen.getByTestId("button-save"));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
    const payload = api.update.mock.calls[0]![1] as { File: File };
    expect(payload.File).toBe(file);
  });

  it("пустое отображаемое имя не проходит сохранение и фокусирует поле", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    const displayName = screen.getByTestId("input-display-name");
    await user.clear(displayName);
    await user.click(screen.getByTestId("button-save"));

    expect(await screen.findByText("Укажи отображаемое имя")).toBeTruthy();
    expect(displayName).toHaveAttribute("aria-invalid", "true");
    expect(document.activeElement).toBe(displayName);
    expect(api.update).not.toHaveBeenCalled();

    await user.type(displayName, "Имя");
    await waitFor(() => {
      expect(screen.queryByText("Укажи отображаемое имя")).toBeNull();
    });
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

  it("detail с success=false показывает «не найдено»", async () => {
    api.detail.mockResolvedValue({
      data: { success: false, message: "Нет такой записи" },
    });

    renderWithListRoute();

    expect(
      await screen.findByRole("heading", { name: "Алерт не найден", level: 2 })
    ).toBeTruthy();
  });
});

describe("MediaInfoEditPage (несохранённые правки и удаление)", () => {
  beforeEach(() => {
    api.detail.mockReset();
    api.detail.mockResolvedValue({
      data: { success: true, data: stored },
    });
    api.update.mockReset();
    api.update.mockResolvedValue({
      data: { success: true, result: stored },
    });
    api.remove.mockReset();
    api.remove.mockResolvedValue({ data: { success: true } });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("показывает индикатор несохранённых изменений и снимает его после сохранения", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    expect(screen.queryByTestId("dirty-indicator")).toBeNull();

    await user.type(screen.getByTestId("input-display-name"), "!");
    expect(screen.getByTestId("dirty-indicator")).toHaveTextContent(
      "Есть несохранённые изменения"
    );

    await user.click(screen.getByTestId("button-save"));
    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
    await waitFor(() => {
      expect(screen.queryByTestId("dirty-indicator")).toBeNull();
    });
  });

  it("при несохранённых правках предупреждает о закрытии вкладки", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    const cleanEvent = new Event("beforeunload", { cancelable: true });
    dispatchEvent(cleanEvent);
    expect(cleanEvent.defaultPrevented).toBe(false);

    await user.type(screen.getByTestId("input-display-name"), "!");
    const dirtyEvent = new Event("beforeunload", { cancelable: true });
    dispatchEvent(dirtyEvent);
    expect(dirtyEvent.defaultPrevented).toBe(true);
  });

  it("уход с несохранёнными правками требует подтверждения", async () => {
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.type(screen.getByTestId("input-display-name"), "!");
    await user.click(screen.getByTestId("button-back"));

    const dialog = await dialogWithTitle("Есть несохранённые изменения");
    expect(screen.queryByText("Список медиа")).toBeNull();

    await user.click(within(dialog).getByRole("button", { name: "Остаться" }));
    expect(screen.queryByText("Список медиа")).toBeNull();

    await user.click(screen.getByTestId("button-back"));
    const secondDialog = await dialogWithTitle("Есть несохранённые изменения");
    await user.click(
      within(secondDialog).getByRole("button", {
        name: "Выйти без сохранения",
      })
    );
    expect(await screen.findByText("Список медиа")).toBeTruthy();
    expect(api.update).not.toHaveBeenCalled();
  });

  it("удаляет запись только после подтверждения в модалке", async () => {
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-delete"));
    const dialog = await dialogWithTitle("Удалить медиа?");
    expect(api.remove).not.toHaveBeenCalled();

    await user.click(within(dialog).getByRole("button", { name: "Отмена" }));
    expect(api.remove).not.toHaveBeenCalled();

    await user.click(screen.getByTestId("button-delete"));
    const secondDialog = await dialogWithTitle("Удалить медиа?");
    await user.click(
      within(secondDialog).getByRole("button", { name: "Удалить" })
    );

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith("media-1");
    });
    expect(await screen.findByText("Список медиа")).toBeTruthy();
  });

  it("отказ удаления и падение удаления показывают ошибку", async () => {
    const user = userEvent.setup();
    renderWithListRoute();
    await screen.findByTestId("input-display-name");

    api.remove.mockResolvedValueOnce({
      data: { success: false, message: "Нельзя удалить" },
    });
    await user.click(screen.getByTestId("button-delete"));
    let dialog = await dialogWithTitle("Удалить медиа?");
    await user.click(within(dialog).getByRole("button", { name: "Удалить" }));
    expect(await screen.findByText("Ошибка: Нельзя удалить")).toBeTruthy();

    api.remove.mockRejectedValueOnce(new Error("Удаление упало"));
    await user.click(screen.getByTestId("button-delete"));
    dialog = await dialogWithTitle("Удалить медиа?");
    await user.click(within(dialog).getByRole("button", { name: "Удалить" }));
    expect(await screen.findByText("Ошибка: Удаление упало")).toBeTruthy();
  });
});

describe("MediaInfoEditPage (запуск алерта)", () => {
  const mediaWithPath = stored;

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

  it("без правок запускает сохранённое состояние сразу", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.click(screen.getByTestId("button-launch-alert"));

    await waitFor(() => {
      expect(mediaAlertsApi.alertsMediaAlertsCreate).toHaveBeenCalledTimes(1);
    });
    expect(mediaAlertsApi.alertsMediaAlertsCreate.mock.calls[0]![0]).toEqual(
      mediaWithPath
    );
    expect(
      await screen.findByText("Алерт отправлен в /pyroalerts")
    ).toBeTruthy();
    expect(api.update).not.toHaveBeenCalled();
  });

  it("с несохранёнными правками предлагает сохранить и запустить", async () => {
    const user = userEvent.setup();
    const savedWithEdits = {
      ...stored,
      metaInfo: { ...stored.metaInfo, displayName: "Новое имя" },
      textInfo: { ...stored.textInfo, text: "Привет" },
    };
    api.update.mockResolvedValue({
      data: { success: true, result: savedWithEdits },
    });
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.clear(screen.getByTestId("input-display-name"));
    await user.type(screen.getByTestId("input-display-name"), "Новое имя");
    await user.type(screen.getByTestId("input-alert-text"), "Привет");
    await user.click(screen.getByTestId("button-launch-alert"));

    const dialog = await dialogWithTitle("Есть несохранённые изменения");
    expect(mediaAlertsApi.alertsMediaAlertsCreate).not.toHaveBeenCalled();

    await user.click(within(dialog).getByRole("button", { name: "Отмена" }));
    expect(api.update).not.toHaveBeenCalled();

    await user.click(screen.getByTestId("button-launch-alert"));
    const secondDialog = await dialogWithTitle("Есть несохранённые изменения");
    await user.click(
      within(secondDialog).getByRole("button", {
        name: "Сохранить и запустить",
      })
    );

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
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
    expect(screen.getByTestId("input-display-name")).toHaveValue("Новое имя");
    await waitFor(() => {
      expect(screen.queryByTestId("dirty-indicator")).toBeNull();
    });
  });

  it("не запускает алерт, если сохранение перед запуском не удалось", async () => {
    api.update.mockResolvedValue({
      data: { success: false, errorMessage: "Запись заблокирована" },
    });
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    await user.type(screen.getByTestId("input-display-name"), "!");
    await user.click(screen.getByTestId("button-launch-alert"));
    const dialog = await dialogWithTitle("Есть несохранённые изменения");
    await user.click(
      within(dialog).getByRole("button", { name: "Сохранить и запустить" })
    );

    expect(
      await screen.findByText("Ошибка: Запись заблокирована")
    ).toBeTruthy();
    expect(mediaAlertsApi.alertsMediaAlertsCreate).not.toHaveBeenCalled();
  });

  it("при невалидном поле закрывает модалку, показывает ошибку и фокусирует поле", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("input-display-name");

    const displayName = screen.getByTestId("input-display-name");
    await user.clear(displayName);
    await user.click(screen.getByTestId("button-launch-alert"));
    const dialog = await dialogWithTitle("Есть несохранённые изменения");
    await user.click(
      within(dialog).getByRole("button", { name: "Сохранить и запустить" })
    );

    expect(await screen.findByText("Укажи отображаемое имя")).toBeTruthy();
    await waitFor(() => {
      expect(document.activeElement).toBe(displayName);
    });
    expect(api.update).not.toHaveBeenCalled();
    expect(mediaAlertsApi.alertsMediaAlertsCreate).not.toHaveBeenCalled();
  });

  it("новый файл сохраняется перед запуском через ту же модалку", async () => {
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

    const dialog = await dialogWithTitle("Есть несохранённые изменения");
    await user.click(
      within(dialog).getByRole("button", { name: "Сохранить и запустить" })
    );

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(1);
    });
    const payload = api.update.mock.calls[0]![1] as { File: File };
    expect(payload.File).toBe(file);
    await waitFor(() => {
      expect(mediaAlertsApi.alertsMediaAlertsCreate).toHaveBeenCalledTimes(1);
    });
  });

  it("запуск без пути к файлу показывает inline-ошибку и фокус", async () => {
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
      await screen.findByText("Укажи путь к файлу, чтобы запустить алерт")
    ).toBeTruthy();
    const pathInput = screen.getByTestId("input-file-path");
    expect(pathInput).toHaveAttribute("aria-invalid", "true");
    expect(document.activeElement).toBe(pathInput);
    expect(mediaAlertsApi.alertsMediaAlertsCreate).not.toHaveBeenCalled();
  });

  it("ошибка отправки показывается уведомлением", async () => {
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
