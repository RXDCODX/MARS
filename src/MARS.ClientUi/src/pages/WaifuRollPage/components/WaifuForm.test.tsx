import { fireEvent, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { useWaifuRollStore } from "../store/useWaifuRollStore";
import WaifuForm from "./WaifuForm";

describe("WaifuForm", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      showForm: false,
      audios: [{ id: "a1", name: "theme", fileExtension: "mp3" } as never],
    });
  });

  it("не рендерится при закрытой форме", () => {
    renderWithProviders(<WaifuForm />);
    expect(screen.queryByPlaceholderText("Имя персонажа")).toBeNull();
  });

  it("рендерит поля и обновляет значения формы", () => {
    useWaifuRollStore.setState({ showForm: true });
    renderWithProviders(<WaifuForm />);
    const nameInput = screen.getByPlaceholderText("Имя персонажа");
    fireEvent.change(nameInput, { target: { value: "Rem" } });
    expect(useWaifuRollStore.getState().waifuFormValues.name).toBe("Rem");

    const animeInput = screen.getByPlaceholderText("Название аниме");
    fireEvent.change(animeInput, { target: { value: "Re:Zero" } });
    expect(useWaifuRollStore.getState().waifuFormValues.anime).toBe("Re:Zero");
  });

  it("отмена закрывает форму", () => {
    useWaifuRollStore.setState({ showForm: true });
    renderWithProviders(<WaifuForm />);
    fireEvent.click(screen.getByRole("button", { name: /отмен/i }));
    expect(useWaifuRollStore.getState().showForm).toBe(false);
  });

  it("загружает аудио при открытии формы с пустым каталогом", () => {
    const loadAudios = vi.fn(async () => undefined);
    useWaifuRollStore.setState({
      showForm: true,
      audios: [],
      loadAudios,
    } as never);
    renderWithProviders(<WaifuForm />);

    expect(loadAudios).toHaveBeenCalledWith({ showToast: false });
  });

  it("обновляет shikiId, manga, imageUrl и возраст", async () => {
    const user = userEvent.setup();
    useWaifuRollStore.setState({ showForm: true });
    renderWithProviders(<WaifuForm />);

    fireEvent.change(screen.getByTestId("input-shiki-id"), {
      target: { value: "shiki-42" },
    });
    expect(useWaifuRollStore.getState().waifuFormValues.shikiId).toBe(
      "shiki-42"
    );

    fireEvent.change(screen.getByPlaceholderText("Название манги"), {
      target: { value: "Re:Zero" },
    });
    expect(useWaifuRollStore.getState().waifuFormValues.manga).toBe("Re:Zero");

    fireEvent.change(screen.getByPlaceholderText("https://..."), {
      target: { value: "https://example.test/rem.png" },
    });
    expect(useWaifuRollStore.getState().waifuFormValues.imageUrl).toBe(
      "https://example.test/rem.png"
    );

    const age = screen.getByTestId("input-age");
    await user.click(age);
    await user.keyboard("{Control>}a{/Control}");
    await user.type(age, "17");
    fireEvent.blur(age);
    expect(useWaifuRollStore.getState().waifuFormValues.age).toBe(17);
  });

  it("выбирает аудио в селекте", async () => {
    const user = userEvent.setup();
    useWaifuRollStore.setState({ showForm: true });
    renderWithProviders(<WaifuForm />);

    fireEvent.mouseDown(screen.getByRole("combobox"));
    await user.click(await screen.findByText("theme (mp3)"));

    expect(useWaifuRollStore.getState().waifuFormValues.audioId).toBe("a1");
  });

  it("сохраняет форму через submitWaifu и показывает результат", async () => {
    const submitWaifu = vi.fn(async () => ({
      success: true,
      message: "Сохранено",
    }));
    useWaifuRollStore.setState({ showForm: true, submitWaifu } as never);
    renderWithProviders(<WaifuForm />);

    fireEvent.click(screen.getByTestId("button-save"));

    await waitFor(() => expect(submitWaifu).toHaveBeenCalledTimes(1));
  });

  it("сохраняет форму при null-результате без тоста", async () => {
    const submitWaifu = vi.fn(async () => null);
    useWaifuRollStore.setState({ showForm: true, submitWaifu } as never);
    renderWithProviders(<WaifuForm />);

    fireEvent.click(screen.getByTestId("button-save"));

    await waitFor(() => expect(submitWaifu).toHaveBeenCalledTimes(1));
  });

  it("кнопка загрузки открывает выбор файла", () => {
    const clickSpy = vi
      .spyOn(HTMLInputElement.prototype, "click")
      .mockImplementation(() => {});
    try {
      useWaifuRollStore.setState({ showForm: true });
      renderWithProviders(<WaifuForm />);

      fireEvent.click(screen.getByTestId("button-upload-audio"));

      expect(clickSpy).toHaveBeenCalled();
    } finally {
      clickSpy.mockRestore();
    }
  });

  it("загружает выбранный аудиофайл без расширения в имени", async () => {
    const uploadAudio = vi.fn(async () => ({
      success: true,
      message: "Загружено",
    }));
    useWaifuRollStore.setState({ showForm: true, uploadAudio } as never);
    renderWithProviders(<WaifuForm />);
    const file = new File(["audio"], "theme-song.mp3", { type: "audio/mpeg" });

    fireEvent.change(screen.getByTestId("input-audio-file"), {
      target: { files: [file] },
    });

    await waitFor(() => {
      expect(uploadAudio).toHaveBeenCalledWith(file, "theme-song");
    });
    expect(
      (screen.getByTestId("input-audio-file") as HTMLInputElement).value
    ).toBe("");
  });

  it("не загружает ничего при пустом выборе файла", async () => {
    const uploadAudio = vi.fn(async () => ({
      success: true,
      message: "Загружено",
    }));
    useWaifuRollStore.setState({ showForm: true, uploadAudio } as never);
    renderWithProviders(<WaifuForm />);

    fireEvent.change(screen.getByTestId("input-audio-file"), {
      target: { files: [] },
    });

    expect(uploadAudio).not.toHaveBeenCalled();
  });
});
