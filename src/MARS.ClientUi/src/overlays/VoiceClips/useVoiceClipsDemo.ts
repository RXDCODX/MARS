/* eslint-disable unicorn/filename-case -- каталог оверлея назван по компоненту, как остальные оверлеи */
import { useCallback, useEffect, useRef, useState } from "react";

import {
  applyAsrEvent,
  EMPTY_TRANSCRIPT,
  hasMediaDevices,
  type TranscriptState,
} from "@/pages/VoiceClipsPage/voiceClipsUi";
import {
  type AsrEngine,
  type AsrLanguage,
  type AsrLoadProgress,
  type MicrophoneSession,
  openMicrophone,
  TinyAsrEngine,
} from "@/shared/asr";

export type VoiceClipsDemoPhase = "idle" | "loading" | "recording";

export interface VoiceClipsDemoResult {
  language: AsrLanguage;
  setLanguage: (language: AsrLanguage) => void;
  phase: VoiceClipsDemoPhase;
  statusText: string;
  transcript: TranscriptState;
  error: string | undefined;
  loadProgress: AsrLoadProgress | undefined;
  mediaDevicesAvailable: boolean;
  start: () => Promise<void>;
  stop: () => void;
}

function errorMessageOf(error: unknown, fallback: string): string {
  if (error instanceof Error && error.message.length > 0) {
    return error.message;
  }

  return fallback;
}

/**
 * Демо локального распознавания: движок и микрофон живут только на время
 * сессии, смена языка во время записи перезапускает её с новым языком.
 */
export function useVoiceClipsDemo(): VoiceClipsDemoResult {
  const [language, setLanguageState] = useState<AsrLanguage>("ru");
  const [phase, setPhase] = useState<VoiceClipsDemoPhase>("idle");
  const [transcript, setTranscript] =
    useState<TranscriptState>(EMPTY_TRANSCRIPT);
  const [statusText, setStatusText] = useState("Готово к записи.");
  const [error, setError] = useState<string | undefined>();
  const [loadProgress, setLoadProgress] = useState<
    AsrLoadProgress | undefined
  >();
  const [mediaDevicesAvailable] = useState(hasMediaDevices);

  const mountedReference = useRef(true);
  const tokenReference = useRef(0);
  const phaseReference = useRef<VoiceClipsDemoPhase>("idle");
  const languageReference = useRef<AsrLanguage>("ru");
  const engineReference = useRef<AsrEngine | undefined>();
  const microphoneReference = useRef<MicrophoneSession | undefined>();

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
  }, []);

  useEffect(() => {
    mountedReference.current = true;

    return () => {
      mountedReference.current = false;
      tokenReference.current += 1;
      cleanupResources();
    };
  }, [cleanupResources]);

  const isCurrent = useCallback(
    (token: number): boolean =>
      mountedReference.current && token === tokenReference.current,
    []
  );

  const setPhaseState = useCallback((next: VoiceClipsDemoPhase) => {
    phaseReference.current = next;
    setPhase(next);
  }, []);

  const haltSession = useCallback(() => {
    tokenReference.current += 1;
    cleanupResources();
  }, [cleanupResources]);

  const failActiveSession = useCallback(
    (token: number, message: string) => {
      if (!isCurrent(token)) return;

      tokenReference.current += 1;
      cleanupResources();
      setPhaseState("idle");
      setLoadProgress(undefined);
      setError(message);
      setStatusText("Ошибка распознавания.");
    },
    [cleanupResources, isCurrent, setPhaseState]
  );

  const startSession = useCallback(
    async (nextLanguage: AsrLanguage) => {
      if (!mountedReference.current) return;

      haltSession();
      const token = tokenReference.current;

      setError(undefined);
      setLoadProgress(undefined);
      setTranscript(EMPTY_TRANSCRIPT);

      if (!hasMediaDevices()) {
        setPhaseState("idle");
        setStatusText("Микрофон недоступен.");
        setError(
          "Микрофон недоступен: браузер не поддерживает getUserMedia или страница открыта не по HTTPS. Откройте страницу по HTTPS или на localhost."
        );
        return;
      }

      setPhaseState("loading");
      setStatusText("Загрузка модели распознавания…");

      try {
        const engine = new TinyAsrEngine({
          onEvent: event => {
            if (isCurrent(token)) {
              setTranscript(previous => applyAsrEvent(previous, event));
            }
          },
          onError: asrError => failActiveSession(token, asrError.message),
          onProgress: progress => {
            if (isCurrent(token)) setLoadProgress(progress);
          },
        });
        engineReference.current = engine;

        await engine.init();
        if (!isCurrent(token)) return;

        await engine.start(nextLanguage);
        if (!isCurrent(token)) return;

        const openedMicrophone = await openMicrophone(undefined, chunk => {
          if (isCurrent(token)) engine.push(chunk);
        });
        if (!isCurrent(token)) {
          openedMicrophone.stop();
          return;
        }

        microphoneReference.current = openedMicrophone;
        setPhaseState("recording");
        setLoadProgress(undefined);
        setStatusText("Идёт запись…");
      } catch (error_) {
        if (!isCurrent(token)) return;

        cleanupResources();
        setPhaseState("idle");
        setLoadProgress(undefined);
        setError(
          errorMessageOf(error_, "Не удалось начать запись с микрофона.")
        );
        setStatusText("Ошибка запуска распознавания.");
      }
    },
    [cleanupResources, failActiveSession, haltSession, isCurrent, setPhaseState]
  );

  const start = useCallback(async () => {
    await startSession(languageReference.current);
  }, [startSession]);

  const stop = useCallback(() => {
    if (!mountedReference.current) return;
    if (phaseReference.current === "idle") return;

    haltSession();
    setPhaseState("idle");
    setLoadProgress(undefined);
    setError(undefined);
    setStatusText("Запись остановлена.");
  }, [haltSession, setPhaseState]);

  const setLanguage = useCallback(
    (next: AsrLanguage) => {
      if (!mountedReference.current) return;
      if (next === languageReference.current) return;

      languageReference.current = next;
      setLanguageState(next);
      if (phaseReference.current !== "idle") {
        void startSession(next);
      }
    },
    [startSession]
  );

  return {
    language,
    setLanguage,
    phase,
    statusText,
    transcript,
    error,
    loadProgress,
    mediaDevicesAvailable,
    start,
    stop,
  };
}
