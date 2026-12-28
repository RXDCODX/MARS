/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { useCallback, useEffect, useRef, useState } from "react";

import {
  ASR_CHUNK_SAMPLES,
  type AsrEngine,
  type AsrError,
  type AsrEvent,
  type AsrLanguage,
  type AsrLoadProgress,
  decodeAudioFile,
  listMicrophones,
  type MicrophoneInfo,
  type MicrophoneSession,
  openMicrophone,
  TinyAsrEngine,
} from "@/shared/asr";
import { KeywordStreamMatcher } from "@/shared/voiceClips/keywordMatcher";

import {
  applyAsrEvent,
  EMPTY_TRANSCRIPT,
  hasMediaDevices,
  readStoredMicrophoneId,
  storeMicrophoneId,
  type TranscriptState,
} from "./voiceClipsUi";

export type RecognitionMode = "listen" | "check";
export type RecognitionSessionKind = "listening" | "recording" | "file";
export type RecognitionSessionPhase = "loading" | "active" | "processing";

export interface RecognitionSettings {
  language: AsrLanguage;
  phrases: string[];
  sensitivity: number;
}

export interface RecognitionSession {
  kind: RecognitionSessionKind;
  phase: RecognitionSessionPhase;
}

export interface UseVoiceClipsRecognitionOptions {
  settings: RecognitionSettings;
  onAutoTrigger: (phrase: string) => void;
}

export interface UseVoiceClipsRecognitionResult {
  mode: RecognitionMode;
  changeMode: (mode: RecognitionMode) => void;
  session: RecognitionSession | undefined;
  transcript: TranscriptState;
  statusText: string;
  error: string | undefined;
  notice: string | undefined;
  loadProgress: AsrLoadProgress | undefined;
  fileProgress: number | undefined;
  microphones: MicrophoneInfo[];
  selectedDeviceId: string;
  selectMicrophone: (deviceId: string) => void;
  mediaDevicesAvailable: boolean;
  startListening: () => Promise<void>;
  startRecording: () => Promise<void>;
  stopSession: () => void;
  processFile: (file: File) => Promise<void>;
  applyRecognitionSettings: (next: RecognitionSettings) => void;
}

interface YieldEntry {
  timer?: ReturnType<typeof setTimeout>;
  resolve: () => void;
}

function errorMessageOf(error: unknown, fallback: string): string {
  if (error instanceof Error && error.message.length > 0) {
    return error.message;
  }

  return fallback;
}

const FILE_CHUNK_SAMPLES = ASR_CHUNK_SAMPLES * 25;

export function useVoiceClipsRecognition({
  settings,
  onAutoTrigger,
}: UseVoiceClipsRecognitionOptions): UseVoiceClipsRecognitionResult {
  const [mode, setMode] = useState<RecognitionMode>("listen");
  const [session, setSession] = useState<RecognitionSession | undefined>();
  const [transcript, setTranscript] =
    useState<TranscriptState>(EMPTY_TRANSCRIPT);
  const [statusText, setStatusText] = useState("Готово к прослушиванию.");
  const [error, setError] = useState<string | undefined>();
  const [notice, setNotice] = useState<string | undefined>();
  const [loadProgress, setLoadProgress] = useState<
    AsrLoadProgress | undefined
  >();
  const [fileProgress, setFileProgress] = useState<number | undefined>();
  const [microphones, setMicrophones] = useState<MicrophoneInfo[]>([]);
  const [selectedDeviceId, setSelectedDeviceId] = useState(
    readStoredMicrophoneId
  );
  const [mediaDevicesAvailable] = useState(hasMediaDevices);

  const settingsReference = useRef(settings);
  const onAutoTriggerReference = useRef(onAutoTrigger);
  const selectedDeviceIdReference = useRef(selectedDeviceId);
  const mountedReference = useRef(true);
  const sessionTokenReference = useRef(0);
  const sessionReference = useRef<RecognitionSession | undefined>();
  const sessionLanguageReference = useRef<AsrLanguage>("ru");
  const engineReference = useRef<AsrEngine | undefined>();
  const microphoneReference = useRef<MicrophoneSession | undefined>();
  const matcherReference = useRef<KeywordStreamMatcher | undefined>();
  const yieldTimersReference = useRef(new Set<YieldEntry>());

  useEffect(() => {
    settingsReference.current = settings;
    onAutoTriggerReference.current = onAutoTrigger;
  }, [settings, onAutoTrigger]);

  const updateSession = useCallback((next: RecognitionSession | undefined) => {
    sessionReference.current = next;
    setSession(next);
  }, []);

  const clearYieldTimers = useCallback(() => {
    for (const entry of yieldTimersReference.current) {
      if (entry.timer !== undefined) clearTimeout(entry.timer);
      entry.resolve();
    }
    yieldTimersReference.current.clear();
  }, []);

  const cleanupResources = useCallback(() => {
    const microphone = microphoneReference.current;
    microphoneReference.current = undefined;
    if (microphone) {
      try {
        microphone.stop();
      } catch {
        // микрофон уже остановлен браузером
      }
    }

    const engine = engineReference.current;
    engineReference.current = undefined;
    if (engine) {
      try {
        void engine.finish().catch(() => {});
      } catch {
        // движок уже остановлен
      }
      try {
        engine.dispose();
      } catch {
        // движок уже освобождён
      }
    }

    clearYieldTimers();
  }, [clearYieldTimers]);

  useEffect(() => {
    mountedReference.current = true;

    return () => {
      mountedReference.current = false;
      sessionTokenReference.current += 1;
      matcherReference.current = undefined;
      cleanupResources();
    };
  }, [cleanupResources]);

  const isCurrent = (token: number): boolean =>
    mountedReference.current && token === sessionTokenReference.current;

  const refreshMicrophones = useCallback(async () => {
    try {
      const devices = await listMicrophones();
      if (!mountedReference.current) return;
      setMicrophones(devices);
    } catch {
      // Список устройств не критичен: микрофон уже открыт браузером.
    }
  }, []);

  const selectMicrophone = useCallback((deviceId: string) => {
    setSelectedDeviceId(deviceId);
    selectedDeviceIdReference.current = deviceId;
    storeMicrophoneId(deviceId);
  }, []);

  const yieldToBrowser = () =>
    new Promise<void>(resolve => {
      const entry: YieldEntry = { resolve };
      entry.timer = setTimeout(() => {
        yieldTimersReference.current.delete(entry);
        resolve();
      }, 0);
      yieldTimersReference.current.add(entry);
    });

  const handleEvent = (
    token: number,
    kind: RecognitionSessionKind,
    event: AsrEvent
  ) => {
    if (!mountedReference.current || token !== sessionTokenReference.current) {
      return;
    }

    setTranscript(previous => applyAsrEvent(previous, event));

    if (kind === "listening" && event.type === "commit") {
      const matcher = matcherReference.current;
      if (!matcher) return;

      for (const match of matcher.addCommit(event.words)) {
        onAutoTriggerReference.current(match.phrase);
      }
    }
  };

  const failActiveSession = useCallback(
    (token: number, message: string) => {
      if (
        !mountedReference.current ||
        token !== sessionTokenReference.current
      ) {
        return;
      }

      sessionTokenReference.current += 1;
      cleanupResources();
      matcherReference.current = undefined;
      updateSession(undefined);
      setLoadProgress(undefined);
      setFileProgress(undefined);
      setError(message);
      setStatusText("Ошибка распознавания.");
    },
    [cleanupResources, updateSession]
  );

  const haltCurrentSession = useCallback(() => {
    sessionTokenReference.current += 1;
    cleanupResources();
    matcherReference.current = undefined;
  }, [cleanupResources]);

  const startMicrophoneSession = async (kind: "listening" | "recording") => {
    if (!mountedReference.current) return;

    haltCurrentSession();
    const token = sessionTokenReference.current;

    setError(undefined);
    setNotice(undefined);
    setLoadProgress(undefined);
    setFileProgress(undefined);
    setTranscript(EMPTY_TRANSCRIPT);

    const currentSettings = settingsReference.current;
    const phrases = currentSettings.phrases.filter(
      phrase => phrase.trim().length > 0
    );

    if (kind === "listening" && phrases.length === 0) {
      updateSession(undefined);
      setStatusText("Прослушивание не запущено.");
      setError(
        "Нельзя начать прослушивание: не задано ни одной ключевой фразы. Добавьте фразы в настройках."
      );
      return;
    }

    if (!hasMediaDevices()) {
      updateSession(undefined);
      setStatusText("Микрофон недоступен.");
      setError(
        "Микрофон недоступен: браузер не поддерживает getUserMedia или страница открыта не по HTTPS. Откройте страницу по HTTPS или на localhost."
      );
      return;
    }

    sessionLanguageReference.current = currentSettings.language;
    matcherReference.current =
      kind === "listening"
        ? new KeywordStreamMatcher(phrases, currentSettings.sensitivity)
        : undefined;
    updateSession({ kind, phase: "loading" });
    setStatusText("Загрузка модели распознавания…");

    try {
      const engine = new TinyAsrEngine({
        onEvent: event => handleEvent(token, kind, event),
        onError: (asrError: AsrError) =>
          failActiveSession(token, asrError.message),
        onProgress: progress => {
          if (isCurrent(token)) setLoadProgress(progress);
        },
      });
      engineReference.current = engine;

      await engine.init();
      if (!isCurrent(token)) return;

      await engine.start(currentSettings.language);
      if (!isCurrent(token)) return;

      const openedMicrophone = await openMicrophone(
        selectedDeviceIdReference.current || undefined,
        chunk => {
          if (isCurrent(token)) engine.push(chunk);
        }
      );
      if (!isCurrent(token)) {
        openedMicrophone.stop();
        return;
      }

      microphoneReference.current = openedMicrophone;
      updateSession({ kind, phase: "active" });
      setLoadProgress(undefined);
      setStatusText(kind === "listening" ? "Слушаю фразы…" : "Идёт запись…");
      void refreshMicrophones();
    } catch (error_) {
      if (!isCurrent(token)) return;

      cleanupResources();
      matcherReference.current = undefined;
      updateSession(undefined);
      setLoadProgress(undefined);
      setFileProgress(undefined);
      setError(
        errorMessageOf(
          error_,
          kind === "listening"
            ? "Не удалось запустить прослушивание."
            : "Не удалось начать запись с микрофона."
        )
      );
      setStatusText("Ошибка запуска распознавания.");
    }
  };

  const startListening = async () => {
    await startMicrophoneSession("listening");
  };

  const startRecording = async () => {
    await startMicrophoneSession("recording");
  };

  const stopSession = () => {
    if (!mountedReference.current) return;

    const current = sessionReference.current;
    if (!current) return;

    haltCurrentSession();
    updateSession(undefined);
    setLoadProgress(undefined);
    setFileProgress(undefined);
    setError(undefined);
    setNotice(undefined);

    switch (current.kind) {
      case "listening": {
        setStatusText("Прослушивание остановлено.");
        break;
      }
      case "recording": {
        setStatusText("Запись остановлена.");
        break;
      }
      case "file": {
        setStatusText("Обработка файла остановлена.");
        break;
      }
    }
  };

  const processFile = async (file: File) => {
    if (!mountedReference.current) return;

    haltCurrentSession();
    const token = sessionTokenReference.current;

    setTranscript(EMPTY_TRANSCRIPT);
    setError(undefined);
    setNotice(undefined);
    setLoadProgress(undefined);
    setFileProgress(0);
    updateSession({ kind: "file", phase: "processing" });
    setStatusText("Обработка файла…");

    let engine: AsrEngine | undefined;

    try {
      const pcm = await decodeAudioFile(file);
      if (!isCurrent(token)) return;

      const language = settingsReference.current.language;
      sessionLanguageReference.current = language;
      matcherReference.current = undefined;

      engine = new TinyAsrEngine({
        onEvent: event => handleEvent(token, "file", event),
        onError: (asrError: AsrError) =>
          failActiveSession(token, asrError.message),
        onProgress: progress => {
          if (isCurrent(token)) setLoadProgress(progress);
        },
      });
      engineReference.current = engine;

      await engine.init();
      if (!isCurrent(token)) return;

      await engine.start(language);
      if (!isCurrent(token)) return;

      setLoadProgress(undefined);
      const total = pcm.length;

      for (let offset = 0; offset < total; offset += FILE_CHUNK_SAMPLES) {
        if (!isCurrent(token)) return;

        const end = Math.min(total, offset + FILE_CHUNK_SAMPLES);
        engine.push(pcm.subarray(offset, end));
        setFileProgress(
          total === 0 ? 100 : Math.min(100, Math.round((end / total) * 100))
        );
        await yieldToBrowser();
      }

      if (!isCurrent(token)) return;

      await engine.finish();
      if (!isCurrent(token)) return;

      if (engineReference.current === engine)
        engineReference.current = undefined;
      engine.dispose();
      engine = undefined;

      updateSession(undefined);
      setLoadProgress(undefined);
      setFileProgress(undefined);
      setStatusText("Файл обработан.");
    } catch (error_) {
      if (engine) {
        if (engineReference.current === engine) {
          engineReference.current = undefined;
        }
        try {
          engine.dispose();
        } catch {
          // движок уже освобождён
        }
      }

      if (!isCurrent(token)) return;

      cleanupResources();
      matcherReference.current = undefined;
      updateSession(undefined);
      setLoadProgress(undefined);
      setFileProgress(undefined);
      setError(errorMessageOf(error_, "Не удалось обработать файл."));
      setStatusText("Ошибка обработки файла.");
    }
  };

  const applyRecognitionSettings = useCallback(
    (next: RecognitionSettings) => {
      settingsReference.current = next;
      const active = sessionReference.current;
      if (!active) return;

      if (next.language !== sessionLanguageReference.current) {
        sessionTokenReference.current += 1;
        cleanupResources();
        matcherReference.current = undefined;
        updateSession(undefined);
        setLoadProgress(undefined);
        setFileProgress(undefined);
        setError(undefined);
        setNotice(
          "Язык распознавания изменён. Активное распознавание остановлено — запустите его заново."
        );
        setStatusText("Остановлено: язык распознавания изменён.");
        return;
      }

      if (active.kind === "listening") {
        matcherReference.current = new KeywordStreamMatcher(
          next.phrases.filter(phrase => phrase.trim().length > 0),
          next.sensitivity
        );
      }
    },
    [cleanupResources, updateSession]
  );

  const changeMode = useCallback(
    (nextMode: RecognitionMode) => {
      if (nextMode === mode) return;

      const active = sessionReference.current;
      if (active) {
        haltCurrentSession();
        updateSession(undefined);
      }

      setMode(nextMode);
      setTranscript(EMPTY_TRANSCRIPT);
      setError(undefined);
      setNotice(undefined);
      setLoadProgress(undefined);
      setFileProgress(undefined);
      setStatusText(
        nextMode === "listen" ? "Готово к прослушиванию." : "Готово к проверке."
      );
    },
    [haltCurrentSession, mode, updateSession]
  );

  return {
    mode,
    changeMode,
    session,
    transcript,
    statusText,
    error,
    notice,
    loadProgress,
    fileProgress,
    microphones,
    selectedDeviceId,
    selectMicrophone,
    mediaDevicesAvailable,
    startListening,
    startRecording,
    stopSession,
    processFile,
    applyRecognitionSettings,
  };
}
