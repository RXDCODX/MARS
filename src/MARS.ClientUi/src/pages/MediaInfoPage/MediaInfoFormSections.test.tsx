import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ComponentProps } from "react";
import { describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { MediaInfoFormSections } from "./MediaInfoFormSections";
import { createDefaultMediaInfo } from "./mediaInfoPageHelpers";

const renderSections = (
  overrides: Partial<ComponentProps<typeof MediaInfoFormSections>> = {}
) => {
  const properties = {
    formData: createDefaultMediaInfo(),
    onChange: vi.fn(),
    onGenerateRewardId: vi.fn(),
    onClearRewardId: vi.fn(),
    onFileSelected: vi.fn(),
    ...overrides,
  };

  render(
    <Providers>
      <MediaInfoFormSections {...properties} />
    </Providers>
  );

  return properties;
};

describe("MediaInfoFormSections", () => {
  it("рендерит все секции формы", () => {
    renderSections();

    expect(screen.getByTestId("media-info-form-sections")).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Основные данные", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Своя награда", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Файл", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Позиция и размер", level: 2 })
    ).toBeTruthy();
  });

  it("передаёт изменения текстовых полей", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    // Поля управляемые: значение приходит из props и в этом тесте не меняется,
    // поэтому проверяется сам факт передачи введённого символа наверх.
    await user.type(screen.getByTestId("input-display-name"), "А");
    await user.type(screen.getByTestId("input-trigger-word"), "!");

    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.displayName",
      "А"
    );
    expect(properties.onChange).toHaveBeenCalledWith(
      "textInfo.triggerWord",
      "!"
    );
  });

  it("делегирует генерацию и очистку reward id", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    await user.click(
      screen.getByRole("button", { name: "Сгенерировать новый reward id" })
    );
    await user.click(screen.getByRole("button", { name: "Очистить привязку" }));

    expect(properties.onGenerateRewardId).toHaveBeenCalledTimes(1);
    expect(properties.onClearRewardId).toHaveBeenCalledTimes(1);
  });

  it("показывает привязанную награду и её стоимость", () => {
    const formData = createDefaultMediaInfo();
    formData.metaInfo.twitchGuid = "reward-uuid";
    formData.metaInfo.twitchPointsCost = 250;

    renderSections({ formData });

    expect(screen.getByText("Награда привязана")).toBeTruthy();
    expect(screen.getByText("reward-uuid")).toBeTruthy();
    expect(screen.getByTestId("input-points-cost")).toHaveValue("250");
  });

  it("переключает флаг поворота", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    await user.click(screen.getByTestId("switch-rotated"));

    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.isRotated",
      true
    );
  });

  it("голосовая активация включена по умолчанию и передаёт переключение", async () => {
    const user = userEvent.setup();
    const properties = renderSections();
    const toggle = screen.getByTestId("switch-voice-activation-enabled");

    expect(toggle).toHaveAttribute("aria-checked", "true");
    expect(screen.getByText("Голосовая активация")).toBeTruthy();

    await user.click(toggle);
    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.isVoiceActivationEnabled",
      false
    );
  });

  it("отсутствующее поле голосовой активации считается включённым", () => {
    const formData = createDefaultMediaInfo();
    const metaInfo = { ...formData.metaInfo };
    delete (metaInfo as Partial<typeof metaInfo>).isVoiceActivationEnabled;
    renderSections({ formData: { ...formData, metaInfo } });

    expect(
      screen.getByTestId("switch-voice-activation-enabled")
    ).toHaveAttribute("aria-checked", "true");
  });

  it("передаёт выбранный локальный файл", () => {
    const properties = renderSections();
    const file = new File(["image"], "picture.png", { type: "image/png" });

    fireEvent.change(screen.getByTestId("input-file-upload"), {
      target: { files: [file] },
    });

    expect(properties.onFileSelected).toHaveBeenCalledWith(file);
  });

  it("показывает предпросмотр изображения по расширению", () => {
    const formData = createDefaultMediaInfo();
    formData.fileInfo.filePath = "/Alerts/uploaded_mems/picture.png";
    formData.fileInfo.fileName = "picture.png";
    formData.fileInfo.extension = ".png";
    formData.metaInfo.displayName = "Картинка";

    renderSections({ formData });

    expect(screen.getByAltText("Картинка")).toHaveAttribute(
      "src",
      "/Alerts/uploaded_mems/picture.png"
    );
  });

  it("alt предпросмотра берёт имя файла, если displayName пустой", () => {
    const formData = createDefaultMediaInfo();
    formData.fileInfo.filePath = "/Alerts/uploaded_mems/picture.png";
    formData.fileInfo.fileName = "picture.png";
    formData.fileInfo.extension = ".png";
    formData.metaInfo.displayName = " ";

    renderSections({ formData });

    expect(screen.getByAltText("picture.png")).toHaveAttribute(
      "src",
      "/Alerts/uploaded_mems/picture.png"
    );
  });
});

describe("MediaInfoFormSections (остальные поля)", () => {
  it("передаёт изменения остальных текстовых полей и textarea", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    await user.type(screen.getByTestId("input-alert-text"), "Привет");
    await user.type(screen.getByTestId("input-text-color"), "x");
    await user.type(screen.getByTestId("input-keywords-color"), "y");
    await user.type(screen.getByTestId("input-file-name"), "f");
    await user.type(screen.getByTestId("input-file-extension"), ".");
    await user.type(screen.getByTestId("input-file-path"), "/");

    expect(properties.onChange).toHaveBeenCalledWith("textInfo.text", "П");
    expect(properties.onChange).toHaveBeenCalledWith(
      "textInfo.textColor",
      "#ffffffx"
    );
    expect(properties.onChange).toHaveBeenCalledWith(
      "textInfo.keyWordsColor",
      "#f7c948y"
    );
    expect(properties.onChange).toHaveBeenCalledWith("fileInfo.fileName", "f");
    expect(properties.onChange).toHaveBeenCalledWith("fileInfo.extension", ".");
    expect(properties.onChange).toHaveBeenCalledWith("fileInfo.filePath", "/");
  });

  it("reward id: пустое значение превращается в undefined, текст — как есть", async () => {
    const user = userEvent.setup();
    const formData = createDefaultMediaInfo();
    formData.metaInfo.twitchGuid = "old-id";
    const properties = renderSections({ formData });

    await user.clear(screen.getByTestId("input-reward-id"));
    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.twitchGuid",
      undefined
    );
  });

  it("reward id: введённый текст передаётся как строка", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    await user.type(screen.getByTestId("input-reward-id"), "a");
    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.twitchGuid",
      "a"
    );
  });

  it("передаёт числовые поля позиции, длительности, громкости и стоимости", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    const setNumber = async (testId: string, value: string) => {
      const input = screen.getByTestId(testId);
      await user.clear(input);
      await user.type(input, value);
      fireEvent.blur(input);
    };

    await setNumber("input-points-cost", "42");
    await setNumber("input-x-coordinate", "11");
    await setNumber("input-y-coordinate", "22");
    await setNumber("input-width", "33");
    await setNumber("input-height", "44");
    await setNumber("input-rotation", "55");
    await setNumber("input-duration", "66");
    await setNumber("input-volume", "77");

    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.twitchPointsCost",
      42
    );
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.xCoordinate",
      11
    );
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.yCoordinate",
      22
    );
    expect(properties.onChange).toHaveBeenCalledWith("positionInfo.width", 33);
    expect(properties.onChange).toHaveBeenCalledWith("positionInfo.height", 44);
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.rotation",
      55
    );
    expect(properties.onChange).toHaveBeenCalledWith("metaInfo.duration", 66);
    expect(properties.onChange).toHaveBeenCalledWith("metaInfo.volume", 77);
  });

  it("переключает все свитчи позиции, поведения и стилей", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    await user.click(screen.getByTestId("switch-resize-requires"));
    await user.click(screen.getByTestId("switch-horizontal-center"));
    await user.click(screen.getByTestId("switch-vertical-center"));
    await user.click(screen.getByTestId("switch-original-size"));
    await user.click(screen.getByTestId("switch-looped"));
    await user.click(screen.getByTestId("switch-enabled"));
    await user.click(screen.getByTestId("switch-vip"));
    await user.click(screen.getByTestId("switch-border"));
    await user.click(screen.getByTestId("switch-letterbox"));

    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.isResizeRequires",
      true
    );
    // Дефолт: isHorizontalCenter/isVerticallCenter/isEnabled = true, isProportion не свитч.
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.isHorizontalCenter",
      false
    );
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.isVerticallCenter",
      false
    );
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.isUseOriginalWidthAndHeight",
      true
    );
    expect(properties.onChange).toHaveBeenCalledWith("metaInfo.isLooped", true);
    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.isEnabled",
      false
    );
    expect(properties.onChange).toHaveBeenCalledWith("metaInfo.vip", true);
    expect(properties.onChange).toHaveBeenCalledWith(
      "stylesInfo.isBorder",
      true
    );
    expect(properties.onChange).toHaveBeenCalledWith(
      "stylesInfo.isShowLetterbox",
      true
    );
  });

  it("switch заморозки выключен при обычном приоритете и работает при High", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    await user.click(screen.getByTestId("switch-freeze-required"));
    expect(properties.onChange).not.toHaveBeenCalledWith(
      "metaInfo.isFreezeRequired",
      expect.anything()
    );
  });

  it("switch заморозки включается при приоритете High", async () => {
    const user = userEvent.setup();
    const formData = createDefaultMediaInfo();
    formData.metaInfo.priority = "High" as typeof formData.metaInfo.priority;
    const properties = renderSections({ formData });

    await user.click(screen.getByTestId("switch-freeze-required"));
    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.isFreezeRequired",
      true
    );
  });

  // NB: клик по обёртке select-а только открывает список. Выбор доводит до
  // onChange последовательность ниже (mouseDown по combobox + клик по опции).
  it.each([
    ["select-file-type", "Audio"],
    ["select-local-file", "Нет"],
    ["select-random-coordinates", "Да"],
    ["select-proportion", "Нет"],
    ["select-priority", "Low"],
  ])(
    "select %s открывает список и показывает опцию %s",
    async (testId, option) => {
      const user = userEvent.setup();
      renderSections();

      const wrapper = screen.getByTestId(testId as string);
      const combobox = wrapper.querySelector('[role="combobox"]');
      await user.click((combobox ?? wrapper) as HTMLElement);

      // Остальные опции может отрезать виртуализация списка antd в jsdom.
      expect(
        await screen.findByRole("option", { name: option as string })
      ).toBeTruthy();
    }
  );

  it("не вызывает onFileSelected при пустом выборе файла и показывает helpText", () => {
    const properties = renderSections({
      helpText: "Укажи путь перед сохранением",
    });

    expect(screen.getByText("Укажи путь перед сохранением")).toBeTruthy();

    fireEvent.change(screen.getByTestId("input-file-upload"), {
      target: { files: [] },
    });
    expect(properties.onFileSelected).not.toHaveBeenCalled();
  });

  it("предпросмотр: аудио, видео, прочий файл и отсутствие превью", () => {
    const make = (extension: string, fileName: string) => {
      const formData = createDefaultMediaInfo();
      formData.fileInfo.filePath = `/media/${fileName}`;
      formData.fileInfo.fileName = fileName;
      formData.fileInfo.extension = extension;
      return formData;
    };

    renderSections({ formData: make(".mp3", "sound.mp3") });
    expect(document.querySelector("audio")).toHaveAttribute(
      "src",
      "/media/sound.mp3"
    );

    renderSections({ formData: make(".mp4", "clip.mp4") });
    expect(document.querySelector("video")).toHaveAttribute(
      "src",
      "/media/clip.mp4"
    );

    renderSections({ formData: make(".txt", "notes.txt") });
    expect(screen.getByText("Файл: notes.txt")).toBeTruthy();
  });

  it("previewUrl имеет приоритет над filePath и включает превью без пути", () => {
    const formData = createDefaultMediaInfo();
    formData.fileInfo.extension = ".GIF";
    formData.fileInfo.filePath = "";
    formData.metaInfo.displayName = "Гифка";

    renderSections({ formData, previewUrl: "blob:preview-1" });

    expect(screen.getByAltText("Гифка")).toHaveAttribute(
      "src",
      "blob:preview-1"
    );
  });

  it("без пути и previewUrl блок предпросмотра отсутствует, награда не привязана", () => {
    renderSections();

    expect(screen.queryByText("Предпросмотр")).toBeNull();
    expect(screen.getByText("Награда не привязана")).toBeTruthy();
    expect(
      screen.getByText("Сейчас можно добавить свой reward id")
    ).toBeTruthy();
    expect(screen.getByTestId("input-preview-format")).toBeDisabled();
  });
});

describe("MediaInfoFormSections (выбор в select-ах и разделитель)", () => {
  // Portal-опции вне React-root в jsdom не доводят события до обработчиков
  // rc-select, а клавиатура на самом combobox работает: фокус, ArrowDown
  // по числу шагов от текущей опции (со wrap-around), Enter. rc-select
  // смотрит keyCode, поэтому fireEvent.keyDown получает его явно.
  const pickByKeyboard = async (
    user: ReturnType<typeof userEvent.setup>,
    testId: string,
    arrowDowns: number
  ) => {
    const wrapper = screen.getByTestId(testId);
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

  it("выборы в select-ах передают значения наверх", async () => {
    const user = userEvent.setup();
    const properties = renderSections();

    await pickByKeyboard(user, "select-file-type", 1);
    expect(properties.onChange).toHaveBeenCalledWith("fileInfo.type", "Audio");

    await pickByKeyboard(user, "select-local-file", 1);
    expect(properties.onChange).toHaveBeenCalledWith(
      "fileInfo.isLocalFile",
      false
    );

    await pickByKeyboard(user, "select-random-coordinates", 1);
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.randomCoordinates",
      true
    );

    await pickByKeyboard(user, "select-proportion", 1);
    expect(properties.onChange).toHaveBeenCalledWith(
      "positionInfo.isProportion",
      false
    );

    await pickByKeyboard(user, "select-priority", 2);
    expect(properties.onChange).toHaveBeenCalledWith(
      "metaInfo.priority",
      "Low"
    );
  });

  it("разделитель ключевых слов передаёт новое значение", () => {
    const properties = renderSections();

    fireEvent.change(screen.getByTestId("input-keyword-delimiter"), {
      target: { value: "@" },
    });

    expect(properties.onChange).toHaveBeenCalledWith(
      "textInfo.keyWordSybmolDelimiter",
      "@"
    );
  });
});
