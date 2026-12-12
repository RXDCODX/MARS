/* eslint-disable unicorn/filename-case -- имя файла повторяет PascalCase-компонент */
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
});
