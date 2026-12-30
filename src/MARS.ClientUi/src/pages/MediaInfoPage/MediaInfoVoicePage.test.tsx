import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import type { VoiceActivationSettingsDto } from "@/shared/api/manual/voiceActivation";
import { Providers } from "@/tests/renderWithProviders";

const apiMocks = vi.hoisted(() => ({
  getSettings: vi.fn(),
  updateSettings: vi.fn(),
  setPaused: vi.fn(),
}));

vi.mock("@/shared/api/manual/voiceActivation", async importOriginal => {
  const actual =
    await importOriginal<
      typeof import("@/shared/api/manual/voiceActivation")
    >();

  class VoiceActivationApi {
    getSettings = apiMocks.getSettings;
    updateSettings = apiMocks.updateSettings;
    setPaused = apiMocks.setPaused;
  }

  return { ...actual, VoiceActivationApi };
});

import { MediaInfoVoicePage } from "./MediaInfoVoicePage";

const settings = (
  overrides: Partial<VoiceActivationSettingsDto> = {}
): VoiceActivationSettingsDto => ({
  globalCooldownSeconds: 5,
  perAlertCooldownSeconds: 30,
  transcriptWindowWords: 20,
  isPaused: false,
  ...overrides,
});

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter>
        <MediaInfoVoicePage />
      </MemoryRouter>
    </Providers>
  );

const setNumber = async (
  user: ReturnType<typeof userEvent.setup>,
  testId: string,
  value: string
) => {
  const input = screen.getByTestId(testId);
  await user.clear(input);
  await user.type(input, value);
  fireEvent.blur(input);
};

describe("MediaInfoVoicePage", () => {
  beforeEach(() => {
    apiMocks.getSettings.mockReset();
    apiMocks.getSettings.mockResolvedValue(settings());
    apiMocks.updateSettings.mockReset();
    apiMocks.setPaused.mockReset();
  });

  it("загружает настройки и сохраняет форму через PUT", async () => {
    apiMocks.getSettings.mockResolvedValueOnce(
      settings({
        globalCooldownSeconds: 7,
        perAlertCooldownSeconds: 45,
        transcriptWindowWords: 15,
      })
    );
    apiMocks.updateSettings.mockImplementationOnce(
      async (request: {
        globalCooldownSeconds: number;
        perAlertCooldownSeconds: number;
        transcriptWindowWords: number;
      }) => settings({ ...request, isPaused: false })
    );
    const user = userEvent.setup();
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Голосовая активация медиа",
        level: 1,
      })
    ).toBeTruthy();
    await waitFor(() => {
      expect(screen.getByTestId("input-global-cooldown")).toHaveValue("7");
    });
    expect(screen.getByTestId("input-per-alert-cooldown")).toHaveValue("45");
    expect(screen.getByTestId("input-transcript-window-words")).toHaveValue(
      "15"
    );

    await setNumber(user, "input-global-cooldown", "12");
    await setNumber(user, "input-per-alert-cooldown", "60");
    await setNumber(user, "input-transcript-window-words", "25");

    await user.click(screen.getByTestId("button-save-voice-activation"));
    await waitFor(() => {
      expect(apiMocks.updateSettings).toHaveBeenCalledWith({
        globalCooldownSeconds: 12,
        perAlertCooldownSeconds: 60,
        transcriptWindowWords: 25,
      });
    });
    expect(
      await screen.findByTestId("voice-activation-save-success")
    ).toBeTruthy();
  });

  it("блокирует форму до завершения начальной загрузки и не затирает ввод", async () => {
    const pending = Promise.withResolvers<VoiceActivationSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(pending.promise);
    renderPage();

    const globalInput = screen.getByTestId("input-global-cooldown");
    const perAlertInput = screen.getByTestId("input-per-alert-cooldown");
    const windowInput = screen.getByTestId("input-transcript-window-words");
    const save = screen.getByTestId("button-save-voice-activation");
    expect(globalInput).toBeDisabled();
    expect(perAlertInput).toBeDisabled();
    expect(windowInput).toBeDisabled();
    expect(save).toBeDisabled();

    await act(async () => {
      pending.resolve(
        settings({
          globalCooldownSeconds: 9,
          perAlertCooldownSeconds: 40,
          transcriptWindowWords: 18,
        })
      );
    });
    await waitFor(() => {
      expect(globalInput).toHaveValue("9");
    });
    expect(perAlertInput).toHaveValue("40");
    expect(windowInput).toHaveValue("18");
    expect(globalInput).not.toBeDisabled();
    expect(perAlertInput).not.toBeDisabled();
    expect(windowInput).not.toBeDisabled();
    expect(save).not.toBeDisabled();
  });

  it("показывает ошибку сохранения", async () => {
    apiMocks.updateSettings.mockRejectedValueOnce(
      new Error("Сервис недоступен")
    );
    const user = userEvent.setup();
    renderPage();
    await waitFor(() => {
      expect(screen.getByTestId("input-global-cooldown")).toHaveValue("5");
    });

    await user.click(screen.getByTestId("button-save-voice-activation"));
    expect(
      await screen.findByTestId("voice-activation-save-error")
    ).toHaveTextContent("Сервис недоступен");
  });

  it("валидирует диапазоны и не отправляет некорректные значения", async () => {
    const user = userEvent.setup();
    renderPage();
    await waitFor(() => {
      expect(screen.getByTestId("input-global-cooldown")).toHaveValue("5");
    });

    await user.clear(screen.getByTestId("input-transcript-window-words"));
    fireEvent.blur(screen.getByTestId("input-transcript-window-words"));

    await user.click(screen.getByTestId("button-save-voice-activation"));
    expect(
      await screen.findByTestId("voice-activation-save-error")
    ).toHaveTextContent("Окно последних слов");
    expect(apiMocks.updateSettings).not.toHaveBeenCalled();
  });

  it("показывает статус распознавания и переключает паузу", async () => {
    apiMocks.setPaused.mockResolvedValueOnce(settings({ isPaused: true }));
    renderPage();
    await waitFor(() => {
      expect(screen.getByTestId("voice-activation-status")).toHaveTextContent(
        "Распознавание активно"
      );
    });

    fireEvent.click(screen.getByTestId("button-pause-recognition"));
    await waitFor(() => {
      expect(apiMocks.setPaused).toHaveBeenCalledWith({ paused: true });
    });
    expect(
      await screen.findByTestId("voice-activation-status")
    ).toHaveTextContent("Распознавание приостановлено");
    expect(screen.getByTestId("button-resume-recognition")).toBeTruthy();
  });
});
