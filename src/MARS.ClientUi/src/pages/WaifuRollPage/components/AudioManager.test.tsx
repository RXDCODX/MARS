import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { useWaifuRollStore } from "../store/useWaifuRollStore";
import AudioManager from "./AudioManager";

const actions = {
  deleteAudio: vi.fn(
    async (
      _id: string
    ): Promise<{ success: boolean; message: string } | null> => ({
      success: true,
      message: "Аудио удалено",
    })
  ),
  uploadAudio: vi.fn(
    async (
      _file: File,
      _name: string
    ): Promise<{ success: boolean; message: string } | null> => ({
      success: true,
      message: "Аудио загружено",
    })
  ),
};

function seed(audios: unknown[] = []) {
  useWaifuRollStore.setState({
    audios,
    ...actions,
  } as never);
}

const renderManager = () =>
  render(
    <Providers>
      <AudioManager />
    </Providers>
  );

describe("AudioManager", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    actions.deleteAudio.mockResolvedValue({
      success: true,
      message: "Аудио удалено",
    });
    actions.uploadAudio.mockResolvedValue({
      success: true,
      message: "Аудио загружено",
    });
    seed();
  });

  it("при пустом списке показывает «Нет загруженных аудио»", () => {
    renderManager();

    expect(screen.getByTestId("audio-manager")).toBeTruthy();
    expect(screen.getByTestId("empty-audios")).toBeTruthy();
    expect(screen.getByText("Нет загруженных аудио")).toBeTruthy();
  });

  it("рендерит треки с именем, расширением и плеером", () => {
    seed([
      {
        id: "a1",
        name: "Трек один",
        fileExtension: ".mp3",
        createdAt: "2026-01-01",
      },
      {
        id: "a2",
        name: "Второй",
        fileExtension: ".wav",
        createdAt: "2026-01-02",
      },
    ]);
    renderManager();

    expect(screen.getByTestId("audio-item-a1")).toBeTruthy();
    expect(screen.getByText("Трек один")).toBeTruthy();
    expect(screen.getByText(".mp3")).toBeTruthy();
    expect(screen.getByTestId("audio-player-a1")).toHaveAttribute(
      "src",
      expect.stringContaining("/api/WaifuRoll/audios/a1/stream")
    );
    expect(screen.getByTestId("audio-player-a2")).toBeTruthy();
  });

  it("удаление вызывает deleteAudio с id трека", async () => {
    seed([
      {
        id: "a1",
        name: "Трек один",
        fileExtension: ".mp3",
        createdAt: "2026-01-01",
      },
    ]);
    renderManager();

    fireEvent.click(screen.getByTestId("button-delete-audio-a1"));

    await waitFor(() => {
      expect(actions.deleteAudio).toHaveBeenCalledWith("a1");
    });
  });

  it("загрузка файла передаёт файл и имя без расширения", async () => {
    renderManager();

    const file = new File(["x"], "my-track.mp3", { type: "audio/mpeg" });
    fireEvent.change(screen.getByTestId("input-audio-file"), {
      target: { files: [file] },
    });

    await waitFor(() => {
      expect(actions.uploadAudio).toHaveBeenCalledWith(file, "my-track");
    });
  });

  it("без файла загрузка не вызывается", () => {
    renderManager();

    fireEvent.change(screen.getByTestId("input-audio-file"), {
      target: { files: [] },
    });

    expect(actions.uploadAudio).not.toHaveBeenCalled();
  });
});
