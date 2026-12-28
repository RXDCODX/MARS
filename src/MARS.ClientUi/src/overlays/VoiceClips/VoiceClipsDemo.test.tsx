/* eslint-disable unicorn/consistent-function-scoping -- моки создаются рядом с vi.mock */
import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AsrError } from "@/shared/asr/types";

interface MockEngine {
  options: {
    onEvent?: (event: unknown) => void;
    onError?: (error: AsrError) => void;
    onProgress?: (progress: {
      phase: "wasm" | "vad" | "model";
      loadedBytes: number;
      totalBytes: number | undefined;
    }) => void;
  };
  init: ReturnType<typeof vi.fn>;
  start: ReturnType<typeof vi.fn>;
  push: ReturnType<typeof vi.fn>;
  finish: ReturnType<typeof vi.fn>;
  dispose: ReturnType<typeof vi.fn>;
}

interface MockMicrophone {
  stop: ReturnType<typeof vi.fn>;
  onChunk: ((chunk: Float32Array) => void) | undefined;
}

const asrMocks = vi.hoisted(() => ({
  engines: [] as MockEngine[],
  microphones: [] as MockMicrophone[],
  initImpl: (): Promise<void> => Promise.resolve(),
  startImpl: (): Promise<void> => Promise.resolve(),
  finishImpl: (): Promise<void> => Promise.resolve(),
  disposeImpl: (): void => {},
  openMicrophone: vi.fn(),
}));

vi.mock("@/shared/asr", () => {
  class TinyAsrEngine {
    options: MockEngine["options"];
    init = vi.fn(() => asrMocks.initImpl());
    start = vi.fn(() => asrMocks.startImpl());
    push = vi.fn();
    finish = vi.fn(() => asrMocks.finishImpl());
    dispose = vi.fn(() => asrMocks.disposeImpl());

    constructor(options: MockEngine["options"]) {
      this.options = options;
      asrMocks.engines.push(this);
    }
  }

  return {
    TinyAsrEngine,
    openMicrophone: asrMocks.openMicrophone,
  };
});

import VoiceClipsDemo from "./VoiceClipsDemo";

const installMediaDevices = (): void => {
  Object.defineProperty(navigator, "mediaDevices", {
    configurable: true,
    value: {
      getUserMedia: vi.fn(),
      enumerateDevices: vi.fn(),
    },
  });
};

describe("VoiceClipsDemo", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.initImpl = () => Promise.resolve();
    asrMocks.startImpl = () => Promise.resolve();
    asrMocks.finishImpl = () => Promise.resolve();
    asrMocks.disposeImpl = () => {};
    asrMocks.openMicrophone.mockImplementation(
      async (
        deviceId: string | undefined,
        onChunk: (chunk: Float32Array) => void
      ) => {
        const stop = vi.fn();
        asrMocks.microphones.push({ stop, onChunk });
        return {
          stream: {} as MediaStream,
          deviceId,
          stop,
          cleanup: stop,
        };
      }
    );
    installMediaDevices();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    Reflect.deleteProperty(navigator, "mediaDevices");
  });

  it("показывает заголовок, выбор языка, кнопку и пустой транскрипт без API", () => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    render(<VoiceClipsDemo />);

    expect(
      screen.getByRole("heading", { name: "Распознавание голоса" })
    ).toBeInTheDocument();
    expect(
      screen.getByText(/Локальное распознавание речи tinyasr/)
    ).toBeInTheDocument();
    const language = screen.getByTestId(
      "voice-clips-demo-language"
    ) as HTMLSelectElement;
    expect(language.value).toBe("ru");
    expect(screen.getByRole("option", { name: "Русский" })).toBeInTheDocument();
    expect(screen.getByRole("option", { name: "English" })).toBeInTheDocument();
    expect(screen.getByTestId("voice-clips-demo-toggle")).toHaveTextContent(
      "Начать запись"
    );
    expect(screen.getByTestId("voice-clips-demo-toggle")).toBeEnabled();
    expect(screen.getByTestId("voice-clips-demo-status")).toHaveTextContent(
      "Готово к записи."
    );
    expect(screen.getByTestId("voice-clips-demo-transcript")).toHaveTextContent(
      "Здесь появится распознанная речь."
    );
    expect(
      screen.queryByTestId("voice-clips-demo-error")
    ).not.toBeInTheDocument();
    expect(
      screen.queryByTestId("voice-clips-demo-media-warning")
    ).not.toBeInTheDocument();
    expect(asrMocks.engines).toHaveLength(0);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("переключает язык до начала записи без запуска движка", async () => {
    const user = userEvent.setup();
    render(<VoiceClipsDemo />);

    await user.selectOptions(
      screen.getByTestId("voice-clips-demo-language"),
      "en"
    );

    expect(
      (screen.getByTestId("voice-clips-demo-language") as HTMLSelectElement)
        .value
    ).toBe("en");
    expect(asrMocks.engines).toHaveLength(0);
  });

  it("запускает запись, показывает прогресс и транскрипт, затем останавливается", async () => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    const user = userEvent.setup();
    render(<VoiceClipsDemo />);

    await user.click(screen.getByTestId("voice-clips-demo-toggle"));

    await waitFor(() => {
      expect(screen.getByTestId("voice-clips-demo-status")).toHaveTextContent(
        "Идёт запись…"
      );
    });
    const engine = asrMocks.engines[0];
    const microphone = asrMocks.microphones[0];
    expect(engine?.init).toHaveBeenCalledTimes(1);
    expect(engine?.start).toHaveBeenCalledWith("ru");
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);
    expect(screen.getByTestId("voice-clips-demo-toggle")).toHaveTextContent(
      "Остановить запись"
    );

    await act(async () => {
      engine?.options.onProgress?.({
        phase: "wasm",
        loadedBytes: 1,
        totalBytes: 2,
      });
    });
    expect(
      screen.getByText("Загрузка модуля распознавания: 50%")
    ).toBeInTheDocument();
    expect(
      screen.getByRole("progressbar", {
        name: "Загрузка модели распознавания",
      })
    ).toHaveValue(50);

    await act(async () => {
      engine?.options.onEvent?.({
        type: "commit",
        words: [
          { text: "Привет", start: 0, end: 0 },
          { text: ",", start: 0, end: 0, join: true },
          { text: "мир", start: 0, end: 0 },
        ],
      });
      engine?.options.onEvent?.({
        type: "partial",
        open: [{ text: "как", start: 0, end: 0 }],
        tail: [{ text: "дела", start: 0, end: 0 }],
      });
    });
    expect(screen.getByTestId("voice-clips-demo-transcript")).toHaveTextContent(
      "Привет, мир как дела"
    );

    const chunk = new Float32Array([1]);
    await act(async () => {
      microphone?.onChunk?.(chunk);
    });
    expect(engine?.push).toHaveBeenCalledWith(chunk);

    await user.click(screen.getByTestId("voice-clips-demo-toggle"));

    expect(screen.getByTestId("voice-clips-demo-status")).toHaveTextContent(
      "Запись остановлена."
    );
    expect(screen.getByTestId("voice-clips-demo-toggle")).toHaveTextContent(
      "Начать запись"
    );
    expect(microphone?.stop).toHaveBeenCalledTimes(1);
    expect(engine?.finish).toHaveBeenCalledTimes(1);
    expect(engine?.dispose).toHaveBeenCalledTimes(1);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("перезапускает запись с новым языком при смене языка во время записи", async () => {
    const user = userEvent.setup();
    render(<VoiceClipsDemo />);

    await user.click(screen.getByTestId("voice-clips-demo-toggle"));
    await waitFor(() => {
      expect(asrMocks.engines).toHaveLength(1);
    });
    await waitFor(() => {
      expect(screen.getByTestId("voice-clips-demo-status")).toHaveTextContent(
        "Идёт запись…"
      );
    });
    const firstEngine = asrMocks.engines[0];
    const firstMicrophone = asrMocks.microphones[0];

    await user.selectOptions(
      screen.getByTestId("voice-clips-demo-language"),
      "en"
    );

    await waitFor(() => {
      expect(asrMocks.engines).toHaveLength(2);
    });
    expect(asrMocks.engines[1]?.start).toHaveBeenCalledWith("en");
    expect(firstMicrophone?.stop).toHaveBeenCalledTimes(1);
    expect(firstEngine?.dispose).toHaveBeenCalledTimes(1);
    await waitFor(() => {
      expect(screen.getByTestId("voice-clips-demo-status")).toHaveTextContent(
        "Идёт запись…"
      );
    });
  });

  it("показывает ошибку движка", async () => {
    const user = userEvent.setup();
    render(<VoiceClipsDemo />);

    await user.click(screen.getByTestId("voice-clips-demo-toggle"));
    await waitFor(() => {
      expect(asrMocks.engines).toHaveLength(1);
    });

    await act(async () => {
      asrMocks.engines[0]?.options.onError?.(
        new AsrError("model", "Не удалось загрузить языковую модель.")
      );
    });

    expect(screen.getByTestId("voice-clips-demo-error")).toHaveTextContent(
      "Не удалось загрузить языковую модель."
    );
    expect(screen.getByTestId("voice-clips-demo-error")).toHaveAttribute(
      "role",
      "alert"
    );
    expect(screen.getByTestId("voice-clips-demo-status")).toHaveTextContent(
      "Ошибка распознавания."
    );
    expect(screen.getByTestId("voice-clips-demo-toggle")).toHaveTextContent(
      "Начать запись"
    );
  });

  it("показывает ошибку запуска записи", async () => {
    asrMocks.openMicrophone.mockRejectedValueOnce(
      new AsrError(
        "permission",
        "Нет доступа к микрофону. Разрешите использование микрофона в настройках браузера."
      )
    );
    const user = userEvent.setup();
    render(<VoiceClipsDemo />);

    await user.click(screen.getByTestId("voice-clips-demo-toggle"));

    await waitFor(() => {
      expect(screen.getByTestId("voice-clips-demo-error")).toHaveTextContent(
        "Нет доступа к микрофону. Разрешите использование микрофона в настройках браузера."
      );
    });
    expect(screen.getByTestId("voice-clips-demo-status")).toHaveTextContent(
      "Ошибка запуска распознавания."
    );
  });

  it("предупреждает и блокирует запуск без mediaDevices", async () => {
    Reflect.deleteProperty(navigator, "mediaDevices");
    const user = userEvent.setup();
    render(<VoiceClipsDemo />);

    const warning = screen.getByTestId("voice-clips-demo-media-warning");
    expect(warning).toHaveAttribute("role", "alert");
    expect(warning).toHaveTextContent("Микрофон недоступен");
    expect(screen.getByTestId("voice-clips-demo-toggle")).toBeDisabled();

    await user.click(screen.getByTestId("voice-clips-demo-toggle"));
    expect(asrMocks.engines).toHaveLength(0);
  });

  it("очищает микрофон и движок при размонтировании", async () => {
    const user = userEvent.setup();
    const { unmount } = render(<VoiceClipsDemo />);

    await user.click(screen.getByTestId("voice-clips-demo-toggle"));
    await waitFor(() => {
      expect(asrMocks.engines).toHaveLength(1);
    });
    const engine = asrMocks.engines[0];
    const microphone = asrMocks.microphones[0];

    unmount();

    expect(microphone?.stop).toHaveBeenCalledTimes(1);
    expect(engine?.finish).toHaveBeenCalledTimes(1);
    expect(engine?.dispose).toHaveBeenCalledTimes(1);
  });
});
