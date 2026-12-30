/* eslint-disable unicorn/filename-case -- каталог оверлея назван по компоненту, как остальные оверлеи */
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import {
  applyAsrEvent,
  cooldownDeadlineFromSettings,
  deadlineFromRemainingSeconds,
  EMPTY_TRANSCRIPT,
  hasMediaDevices,
  type TranscriptState,
} from "@/pages/VoiceClipsPage/voiceClipsUi";
import { VoiceActivationApi } from "@/shared/api/manual/voiceActivation";
import {
  isVoiceClipsCooldownError,
  VoiceClipsApi,
  type VoiceClipSettingsDto,
} from "@/shared/api/manual/voiceClips";
import {
  type AsrEngine,
  type AsrEvent,
  listMicrophones,
  type MicrophoneInfo,
  type MicrophoneSession,
  openMicrophone,
  TinyAsrEngine,
} from "@/shared/asr";
import { messageOf } from "@/shared/types/OperationResult";
import { KeywordStreamMatcher } from "@/shared/voiceClips/keywordMatcher";

import {
  activeOverlayPhrases,
  commitWordsText,
  isSamePhraseList,
  type OverlayLastTrigger,
  overlayRetryDelay,
  overlayTriggerStatusFromEntry,
  readOverlayMicrophoneId,
  storeOverlayMicrophoneId,
  VOICE_ACTIVATION_POLL_MS,
  VOICE_CLIPS_SETTINGS_POLL_MS,
  type VoiceClipsOverlayStatus,
} from "./voiceClipsOverlayUi";

export interface UseVoiceClipsOverlayOptions {
  debug?: boolean;
}

export interface UseVoiceClipsOverlayResult {
  status: VoiceClipsOverlayStatus;
  isPaused: boolean;
  settings: VoiceClipSettingsDto | undefined;
  settingsError: string | undefined;
  transcript: TranscriptState;
  microphones: MicrophoneInfo[];
  selectedDeviceId: string;
  selectMicrophone: (deviceId: string) => void;
  cooldownDeadline: number | undefined;
  lastTrigger: OverlayLastTrigger | undefined;
}

const LISTENING_STATUS: VoiceClipsOverlayStatus = {
  kind: "listening",
  text: "Слушаю фразы…",
};

const LISTENING_NO_PHRASES_STATUS: VoiceClipsOverlayStatus = {
  kind: "listening",
  text: "Слушаю речь: фразы голосовых клипов не заданы.",
};

const CHECKING_PAUSE_STATUS: VoiceClipsOverlayStatus = {
  kind: "checking-pause",
  text: "Проверка статуса паузы…",
};

const LOADING_MODEL_STATUS: VoiceClipsOverlayStatus = {
  kind: "loading-model",
  text: "Загрузка модели распознавания…",
};

const LOADING_SETTINGS_STATUS: VoiceClipsOverlayStatus = {
  kind: "loading-settings",
  text: "Загрузка настроек…",
};

const PAUSED_STATUS: VoiceClipsOverlayStatus = {
  kind: "paused",
  text: "Распознавание речи приостановлено.",
};

const MEDIA_DEVICES_MESSAGE =
  "Микрофон недоступен: браузер не поддерживает getUserMedia или страница открыта не по HTTPS.";

export function useVoiceClipsOverlay({
  debug = false,
}: UseVoiceClipsOverlayOptions = {}): UseVoiceClipsOverlayResult {
  const api = useMemo(() => new VoiceClipsApi(), []);
  const activationApi = useMemo(() => new VoiceActivationApi(), []);
  const [status, setStatus] = useState<VoiceClipsOverlayStatus>(
    LOADING_SETTINGS_STATUS
  );
  const [isPaused, setIsPaused] = useState(false);
  const [settings, setSettings] = useState<VoiceClipSettingsDto>();
  const [settingsError, setSettingsError] = useState<string>();
  const [transcript, setTranscript] =
    useState<TranscriptState>(EMPTY_TRANSCRIPT);
  const [microphones, setMicrophones] = useState<MicrophoneInfo[]>([]);
  const [lastTrigger, setLastTrigger] = useState<OverlayLastTrigger>();
  const [cooldownDeadline, setCooldownDeadline] = useState<number>();
  const [selectedDeviceId, setSelectedDeviceId] = useState(() =>
    debug ? readOverlayMicrophoneId() : ""
  );

  const mountedReference = useRef(true);
  const pauseKnownReference = useRef(false);
  const pausedReference = useRef(false);
  const settingsReference = useRef<VoiceClipSettingsDto>();
  const settingsLoadFailedReference = useRef(false);
  const selectedDeviceIdReference = useRef(selectedDeviceId);
  const cooldownDeadlineReference = useRef<number>();
  const sessionTokenReference = useRef(0);
  const sessionIdReference = useRef<string | undefined>(undefined);
  const retryAttemptReference = useRef(0);
  const retryTimerReference = useRef<ReturnType<typeof setTimeout>>();
  const engineReference = useRef<AsrEngine>();
  const microphoneReference = useRef<MicrophoneSession>();
  const matcherReference = useRef<KeywordStreamMatcher>();
  const triggerInFlightReference = useRef(false);
  const triggerAbortReference = useRef<AbortController>();
  const cooldownRevisionReference = useRef(0);
  const startSessionReference = useRef<(() => void) | undefined>(undefined);

  const updateStatus = useCallback((next: VoiceClipsOverlayStatus) => {
    if (mountedReference.current) setStatus(next);
  }, []);

  const updateCooldownDeadline = useCallback((deadline: number | undefined) => {
    cooldownDeadlineReference.current = deadline;
    setCooldownDeadline(deadline);
  }, []);

  const cleanupResources = useCallback(() => {
    sessionIdReference.current = undefined;
    const microphone = microphoneReference.current;
    microphoneReference.current = undefined;
    if (microphone) {
      try {
        microphone.stop();
      } catch {
        // Микрофон уже остановлен браузером.
      }
    }

    const engine = engineReference.current;
    engineReference.current = undefined;
    if (!engine) return;
    try {
      void Promise.resolve(engine.finish()).catch(() => {});
    } catch {
      // Движок уже остановлен.
    }
    try {
      engine.dispose();
    } catch {
      // Движок уже освобождён.
    }
  }, []);

  const clearRetryTimer = useCallback(() => {
    if (retryTimerReference.current === undefined) {
      return;
    }

    clearTimeout(retryTimerReference.current);
    retryTimerReference.current = undefined;
  }, []);

  const scheduleRetry = useCallback(
    (message: string) => {
      clearRetryTimer();
      const delay = overlayRetryDelay(retryAttemptReference.current);
      retryAttemptReference.current += 1;
      updateStatus({
        kind: "retry",
        text: `Повтор через ${Math.ceil(delay / 1000)} с: ${message}`,
      });
      retryTimerReference.current = setTimeout(() => {
        retryTimerReference.current = undefined;
        startSessionReference.current?.();
      }, delay);
    },
    [clearRetryTimer, updateStatus]
  );

  const handleAutoTrigger = useCallback(
    (phrase: string) => {
      const deadline = cooldownDeadlineReference.current;
      if (deadline !== undefined && deadline > Date.now()) return;
      if (triggerInFlightReference.current) return;

      triggerInFlightReference.current = true;
      const controller = new AbortController();
      triggerAbortReference.current = controller;

      void (async () => {
        try {
          const response = await api.trigger(
            { phrase, source: "auto" },
            { signal: controller.signal }
          );
          if (!mountedReference.current || controller.signal.aborted) return;

          cooldownRevisionReference.current += 1;
          setLastTrigger({
            phrase,
            status: overlayTriggerStatusFromEntry(response.entry.status),
            message: response.entry.error ?? undefined,
            clipUrl: response.entry.clipUrl ?? undefined,
            editUrl: response.entry.editUrl ?? undefined,
          });
          updateCooldownDeadline(
            deadlineFromRemainingSeconds(response.cooldownRemainingSeconds)
          );
        } catch (error) {
          if (!mountedReference.current || controller.signal.aborted) return;

          if (isVoiceClipsCooldownError(error)) {
            cooldownRevisionReference.current += 1;
            const remaining = error.cooldownRemainingSeconds;
            if (remaining !== undefined) {
              updateCooldownDeadline(deadlineFromRemainingSeconds(remaining));
            }
            setLastTrigger({
              phrase,
              status: "cooldown",
              message: error.message || "Кулдаун ещё не истёк.",
            });
            return;
          }

          setLastTrigger({
            phrase,
            status: "error",
            message: messageOf(
              error,
              `Не удалось создать клип по фразе «${phrase}».`
            ),
          });
        } finally {
          if (triggerAbortReference.current === controller) {
            triggerAbortReference.current = undefined;
          }
          triggerInFlightReference.current = false;
        }
      })();
    },
    [api, updateCooldownDeadline]
  );

  const handleEvent = useCallback(
    (token: number, event: AsrEvent) => {
      if (
        !mountedReference.current ||
        token !== sessionTokenReference.current
      ) {
        return;
      }

      if (debug) {
        setTranscript(previous => applyAsrEvent(previous, event));
      }

      if (event.type === "commit") {
        const sessionId = sessionIdReference.current;
        const text = commitWordsText(event.words);
        if (
          pauseKnownReference.current &&
          !pausedReference.current &&
          sessionId &&
          text.length > 0
        ) {
          void activationApi
            .postSpeechCommit({ sessionId, text })
            .catch(() => {});
        }

        const matcher = matcherReference.current;
        if (matcher) {
          for (const match of matcher.addCommit(event.words)) {
            handleAutoTrigger(match.phrase);
          }
        }
      }
    },
    [activationApi, debug, handleAutoTrigger]
  );

  const failSession = useCallback(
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
      scheduleRetry(message);
    },
    [cleanupResources, scheduleRetry]
  );

  const refreshMicrophones = useCallback(async () => {
    try {
      const devices = await listMicrophones();
      if (!mountedReference.current) return;
      setMicrophones(devices);
    } catch {
      // Список устройств не критичен: микрофон уже открыт браузером.
    }
  }, []);

  const startSession = useCallback(async () => {
    if (
      !mountedReference.current ||
      !pauseKnownReference.current ||
      pausedReference.current
    ) {
      return;
    }

    clearRetryTimer();
    const token = ++sessionTokenReference.current;
    cleanupResources();
    matcherReference.current = undefined;

    const current = settingsReference.current;
    if (!current) return;

    if (!hasMediaDevices()) {
      scheduleRetry(MEDIA_DEVICES_MESSAGE);
      return;
    }

    const phrases = activeOverlayPhrases(current.phrases);
    setTranscript(EMPTY_TRANSCRIPT);
    updateStatus(LOADING_MODEL_STATUS);
    sessionIdReference.current = crypto.randomUUID();
    const language = current.language === "en" ? "en" : "ru";
    matcherReference.current =
      phrases.length > 0
        ? new KeywordStreamMatcher(phrases, current.sensitivity)
        : undefined;
    if (debug) void refreshMicrophones();

    const isCurrent = (): boolean =>
      mountedReference.current && token === sessionTokenReference.current;

    try {
      const engine = new TinyAsrEngine({
        onEvent: event => handleEvent(token, event),
        onError: error => failSession(token, error.message),
      });
      engineReference.current = engine;

      await engine.init();
      if (!isCurrent()) return;

      await engine.start(language);
      if (!isCurrent()) return;

      const deviceId = debug
        ? selectedDeviceIdReference.current || undefined
        : undefined;
      const microphone = await openMicrophone(deviceId, chunk => {
        if (isCurrent()) engine.push(chunk);
      });
      if (!isCurrent()) {
        microphone.stop();
        return;
      }

      microphoneReference.current = microphone;
      retryAttemptReference.current = 0;
      updateStatus(
        matcherReference.current
          ? LISTENING_STATUS
          : LISTENING_NO_PHRASES_STATUS
      );
    } catch (error) {
      if (!isCurrent()) return;
      failSession(
        token,
        messageOf(error, "Не удалось запустить распознавание речи.")
      );
    }
  }, [
    clearRetryTimer,
    cleanupResources,
    debug,
    failSession,
    handleEvent,
    refreshMicrophones,
    scheduleRetry,
    updateStatus,
  ]);

  const applySettings = useCallback(
    (next: VoiceClipSettingsDto, shouldSyncCooldown = true) => {
      const previous = settingsReference.current;
      settingsReference.current = next;
      settingsLoadFailedReference.current = false;
      setSettings(next);
      setSettingsError(undefined);
      if (shouldSyncCooldown) {
        updateCooldownDeadline(cooldownDeadlineFromSettings(next));
      }
      if (!pauseKnownReference.current) {
        updateStatus(CHECKING_PAUSE_STATUS);
        return;
      }
      if (pausedReference.current) return;

      if (!previous) {
        retryAttemptReference.current = 0;
        void startSession();
        return;
      }

      if (previous.language !== next.language) {
        retryAttemptReference.current = 0;
        void startSession();
        return;
      }

      const nextPhrases = activeOverlayPhrases(next.phrases);
      const previousPhrases = activeOverlayPhrases(previous.phrases);
      const hasPhrasesChanged = !isSamePhraseList(previousPhrases, nextPhrases);
      const isSensitivityChanged = previous.sensitivity !== next.sensitivity;
      if (!hasPhrasesChanged && !isSensitivityChanged) return;

      if (nextPhrases.length === 0) {
        matcherReference.current = undefined;
        if (microphoneReference.current) {
          updateStatus(LISTENING_NO_PHRASES_STATUS);
        }
        return;
      }

      if (
        matcherReference.current === undefined &&
        sessionIdReference.current !== undefined
      ) {
        matcherReference.current = new KeywordStreamMatcher(
          nextPhrases,
          next.sensitivity
        );
        if (microphoneReference.current) updateStatus(LISTENING_STATUS);
        return;
      }

      if (matcherReference.current !== undefined) {
        matcherReference.current = new KeywordStreamMatcher(
          nextPhrases,
          next.sensitivity
        );
        if (microphoneReference.current && previousPhrases.length === 0) {
          updateStatus(LISTENING_STATUS);
        }
        return;
      }

      if (previousPhrases.length === 0) {
        retryAttemptReference.current = 0;
        void startSession();
      }
    },
    [startSession, updateCooldownDeadline, updateStatus]
  );

  const applyPaused = useCallback(
    (shouldPause: boolean) => {
      const wasKnown = pauseKnownReference.current;
      const wasPaused = pausedReference.current;
      pauseKnownReference.current = true;
      pausedReference.current = shouldPause;
      if (mountedReference.current) setIsPaused(shouldPause);

      if (shouldPause) {
        if (wasKnown && wasPaused) return;

        sessionTokenReference.current += 1;
        cleanupResources();
        matcherReference.current = undefined;
        clearRetryTimer();
        setTranscript(EMPTY_TRANSCRIPT);
        updateStatus(PAUSED_STATUS);
        return;
      }

      if (wasKnown && !wasPaused) return;

      retryAttemptReference.current = 0;
      const current = settingsReference.current;
      if (!current) {
        if (!settingsLoadFailedReference.current) {
          updateStatus(LOADING_SETTINGS_STATUS);
        }
        return;
      }
      void startSession();
    },
    [cleanupResources, clearRetryTimer, startSession, updateStatus]
  );

  const selectMicrophone = useCallback(
    (deviceId: string) => {
      if (!mountedReference.current) return;
      if (!debug || deviceId === selectedDeviceIdReference.current) return;

      selectedDeviceIdReference.current = deviceId;
      setSelectedDeviceId(deviceId);
      storeOverlayMicrophoneId(deviceId);
      retryAttemptReference.current = 0;
      void startSession();
    },
    [debug, startSession]
  );

  useEffect(() => {
    startSessionReference.current = () => {
      void startSession();
    };
  }, [startSession]);

  useEffect(() => {
    mountedReference.current = true;

    return () => {
      mountedReference.current = false;
      sessionTokenReference.current += 1;
      cleanupResources();
      matcherReference.current = undefined;
      clearRetryTimer();
      triggerAbortReference.current?.abort();
      triggerAbortReference.current = undefined;
    };
  }, [cleanupResources, clearRetryTimer]);

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;
    let sequence = 0;

    const load = async () => {
      const requestId = ++sequence;
      const cooldownRevision = cooldownRevisionReference.current;
      try {
        const result = await api.getSettings({ signal: controller.signal });
        if (!isActive || controller.signal.aborted || requestId !== sequence) {
          return;
        }
        applySettings(
          result,
          cooldownRevision === cooldownRevisionReference.current
        );
      } catch (error) {
        if (!isActive || controller.signal.aborted || requestId !== sequence) {
          return;
        }
        const message = messageOf(
          error,
          "Не удалось загрузить настройки голосовых клипов."
        );
        settingsLoadFailedReference.current = true;
        setSettingsError(message);
        if (!settingsReference.current) {
          updateStatus({
            kind: "error",
            text: `Ошибка настроек: ${message}`,
          });
        }
      }
    };

    void load();
    const interval = setInterval(() => {
      void load();
    }, VOICE_CLIPS_SETTINGS_POLL_MS);

    return () => {
      isActive = false;
      controller.abort();
      clearInterval(interval);
    };
  }, [api, applySettings, updateStatus]);

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;
    let sequence = 0;

    const load = async () => {
      const requestId = ++sequence;
      try {
        const result = await activationApi.getSettings({
          signal: controller.signal,
        });
        if (!isActive || controller.signal.aborted || requestId !== sequence) {
          return;
        }
        applyPaused(result.isPaused);
      } catch {
        // Ошибка опроса паузы не меняет уже известное состояние; пока оно
        // неизвестно, распознавание не стартует и опрос продолжается.
      }
    };

    void load();
    const interval = setInterval(() => {
      void load();
    }, VOICE_ACTIVATION_POLL_MS);

    return () => {
      isActive = false;
      controller.abort();
      clearInterval(interval);
    };
  }, [activationApi, applyPaused]);

  return {
    status,
    isPaused,
    settings,
    settingsError,
    transcript,
    microphones,
    selectedDeviceId,
    selectMicrophone,
    cooldownDeadline,
    lastTrigger,
  };
}
