/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { Button, Card, StateBlock } from "@/components/ui";
import {
  type TestVoiceClipNotificationRequest,
  type UpdateVoiceClipSettingsRequest,
  type VoiceClipNotificationTestResponse,
  VoiceClipsApi,
  VoiceClipsApiError,
  type VoiceClipSettingsDto,
} from "@/shared/api/manual/voiceClips";
import { messageOf } from "@/shared/types/OperationResult";
import { DEFAULT_KEYWORD_SENSITIVITY } from "@/shared/voiceClips/keywordMatcher";

import VoiceClipsActionsCard from "./components/VoiceClipsActionsCard";
import VoiceClipsHistoryCard from "./components/VoiceClipsHistoryCard";
import VoiceClipsRecognitionCard, {
  type RecognitionMessage,
} from "./components/VoiceClipsRecognitionCard";
import VoiceClipsSettingsCard from "./components/VoiceClipsSettingsCard";
import { useCooldownRemaining } from "./useCooldownRemaining";
import {
  useVoiceClipsHistory,
  VOICE_CLIPS_HISTORY_LIMIT,
} from "./useVoiceClipsHistory";
import {
  type RecognitionSettings,
  useVoiceClipsRecognition,
} from "./useVoiceClipsRecognition";
import {
  cooldownDeadlineFromSettings,
  deadlineFromRemainingSeconds,
  MANUAL_CLIP_PHRASE,
} from "./voiceClipsUi";

function asError(error: unknown): Error {
  return error instanceof Error ? error : new Error(String(error));
}

const VoiceClipsPage: React.FC = () => {
  const api = useMemo(() => new VoiceClipsApi(), []);
  const mountedReference = useRef(true);

  useEffect(() => {
    mountedReference.current = true;

    return () => {
      mountedReference.current = false;
    };
  }, []);

  const [settings, setSettings] = useState<VoiceClipSettingsDto>();
  const [settingsLoading, setSettingsLoading] = useState(true);
  const [settingsError, setSettingsError] = useState<Error>();
  const [settingsReloadKey, setSettingsReloadKey] = useState(0);
  const [cooldownDeadline, setCooldownDeadline] = useState<number>();
  const cooldownRemaining = useCooldownRemaining(cooldownDeadline);
  const cooldownDeadlineReference = useRef(cooldownDeadline);
  const updateCooldownDeadline = useCallback((deadline: number | undefined) => {
    cooldownDeadlineReference.current = deadline;
    setCooldownDeadline(deadline);
  }, []);
  const [autoTriggerMessage, setAutoTriggerMessage] =
    useState<RecognitionMessage>();
  const autoTriggerInFlightReference = useRef(false);

  const history = useVoiceClipsHistory(api);
  const { addEntry: addHistoryEntry } = history;

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;

    setSettingsLoading(true);
    setSettingsError(undefined);

    const load = async () => {
      try {
        const result = await api.getSettings({ signal: controller.signal });
        if (!isActive || controller.signal.aborted) return;

        setSettings(result);
        updateCooldownDeadline(cooldownDeadlineFromSettings(result));
        setSettingsError(undefined);
      } catch (error) {
        if (!isActive || controller.signal.aborted) return;
        setSettingsError(asError(error));
      } finally {
        if (isActive && !controller.signal.aborted) {
          setSettingsLoading(false);
        }
      }
    };

    void load();

    return () => {
      isActive = false;
      controller.abort();
    };
  }, [api, settingsReloadKey, updateCooldownDeadline]);

  const recognitionSettings = useMemo<RecognitionSettings>(
    () => ({
      language: settings?.language === "en" ? "en" : "ru",
      phrases: settings?.phrases ?? [],
      sensitivity: settings?.sensitivity ?? DEFAULT_KEYWORD_SENSITIVITY,
    }),
    [settings]
  );

  const handleAutoTrigger = useCallback(
    (phrase: string) => {
      const deadline = cooldownDeadlineReference.current;
      if (deadline !== undefined && deadline > Date.now()) {
        return;
      }
      if (autoTriggerInFlightReference.current) {
        return;
      }

      autoTriggerInFlightReference.current = true;
      setAutoTriggerMessage(undefined);

      void (async () => {
        try {
          const response = await api.trigger({ phrase, source: "auto" });
          if (!mountedReference.current) return;

          addHistoryEntry(response.entry);
          updateCooldownDeadline(
            deadlineFromRemainingSeconds(response.cooldownRemainingSeconds)
          );
          setAutoTriggerMessage({
            kind: response.entry.status === "failed" ? "error" : "success",
            text:
              response.entry.status === "creating"
                ? `Клип создаётся по фразе «${phrase}».`
                : response.entry.status === "ready"
                  ? `Клип готов по фразе «${phrase}».`
                  : response.entry.status === "failed"
                    ? `Не удалось создать клип по фразе «${phrase}»: ${response.entry.error ?? "Twitch вернул ошибку."}`
                    : `Запрос по фразе «${phrase}» отправлен.`,
          });
        } catch (error) {
          if (!mountedReference.current) return;

          if (error instanceof VoiceClipsApiError && error.isCooldown) {
            const remaining = error.cooldownRemainingSeconds;
            if (remaining !== undefined) {
              updateCooldownDeadline(deadlineFromRemainingSeconds(remaining));
            }
            setAutoTriggerMessage({
              kind: "error",
              text:
                error.message ||
                `Кулдаун ещё не истёк${remaining === undefined ? "" : `: осталось ${remaining} с`}.`,
            });
            return;
          }

          setAutoTriggerMessage({
            kind: "error",
            text: messageOf(
              error,
              `Не удалось создать клип по фразе «${phrase}».`
            ),
          });
        } finally {
          autoTriggerInFlightReference.current = false;
        }
      })();
    },
    [addHistoryEntry, api, updateCooldownDeadline]
  );

  const recognition = useVoiceClipsRecognition({
    settings: recognitionSettings,
    onAutoTrigger: handleAutoTrigger,
  });
  const { applyRecognitionSettings } = recognition;

  const handleSaveSettings = useCallback(
    async (
      request: UpdateVoiceClipSettingsRequest
    ): Promise<VoiceClipSettingsDto> => {
      const saved = await api.updateSettings(request);
      if (mountedReference.current) {
        setSettings(saved);
        updateCooldownDeadline(cooldownDeadlineFromSettings(saved));
        applyRecognitionSettings({
          language: saved.language === "en" ? "en" : "ru",
          phrases: saved.phrases,
          sensitivity: saved.sensitivity,
        });
      }
      return saved;
    },
    [api, applyRecognitionSettings, updateCooldownDeadline]
  );

  const handleTestNotification = useCallback(
    (
      request: TestVoiceClipNotificationRequest
    ): Promise<VoiceClipNotificationTestResponse> =>
      api.testNotification(request),
    [api]
  );

  const handleResetCooldown = useCallback(async () => {
    const saved = await api.resetCooldown();
    if (mountedReference.current) {
      setSettings(saved);
      updateCooldownDeadline(cooldownDeadlineFromSettings(saved));
    }
  }, [api, updateCooldownDeadline]);

  const handleManualClip = useCallback(async (): Promise<string> => {
    const response = await api.trigger({
      phrase: MANUAL_CLIP_PHRASE,
      source: "manual",
    });
    if (mountedReference.current) {
      addHistoryEntry(response.entry);
    }

    if (response.entry.status === "failed") {
      throw new Error(
        `Twitch не создал клип: ${response.entry.error ?? "неизвестная ошибка."}`
      );
    }

    if (response.entry.status === "ready") {
      return "Клип готов.";
    }

    return "Клип создаётся на Twitch…";
  }, [addHistoryEntry, api]);

  return (
    <div className="mx-auto min-h-screen w-full max-w-[1100px] px-4 py-6 sm:px-6 sm:py-8">
      <header className="mb-6">
        <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
          Голосовые клипы
        </h1>
        <p className="mt-2 mb-0 max-w-[780px] text-sm leading-relaxed text-[var(--site-text-secondary)]">
          Локальное прослушивание микрофона через tinyasr, проверка
          распознавания и ключевых фраз, настройка серверного кулдауна, ручное
          создание клипов Twitch и история.
        </p>
      </header>

      <div className="flex flex-col gap-4">
        {settingsLoading && !settings ? (
          <Card>
            <StateBlock.Loading description="Загрузка настроек голосовых клипов..." />
          </Card>
        ) : settingsError && !settings ? (
          <Card>
            <StateBlock.Error
              title="Не удалось загрузить настройки голосовых клипов"
              subTitle={messageOf(settingsError, "Неизвестная ошибка")}
              extra={
                <Button
                  onClick={() => setSettingsReloadKey(value => value + 1)}
                >
                  Повторить
                </Button>
              }
            />
          </Card>
        ) : settings ? (
          <>
            <div className="grid grid-cols-1 items-start gap-4 lg:grid-cols-[minmax(0,1.45fr)_minmax(0,1fr)]">
              <VoiceClipsSettingsCard
                settings={settings}
                onSave={handleSaveSettings}
                onTestNotification={handleTestNotification}
              />
              <VoiceClipsActionsCard
                cooldownRemainingSeconds={cooldownRemaining}
                cooldownSeconds={settings.cooldownSeconds}
                onResetCooldown={handleResetCooldown}
                onManualClip={handleManualClip}
              />
            </div>

            <VoiceClipsRecognitionCard
              recognition={recognition}
              phrases={recognitionSettings.phrases}
              sensitivity={recognitionSettings.sensitivity}
              autoTriggerMessage={autoTriggerMessage}
            />
          </>
        ) : undefined}

        <VoiceClipsHistoryCard history={history} />

        <footer className="pt-1 pb-2 text-xs leading-relaxed text-[var(--site-text-secondary)]">
          Распознавание речи выполняется локально в браузере через{" "}
          <a
            href="https://github.com/dkaraush/tinyasr"
            target="_blank"
            rel="noreferrer"
            className="font-medium text-[var(--site-text-accent)] underline underline-offset-2 hover:text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
          >
            tinyasr
          </a>{" "}
          (GPL-3.0-or-later). Аудио не отправляется на сервер; на сервер уходят
          только запросы настройки, создания клипа и истории (до{" "}
          {VOICE_CLIPS_HISTORY_LIMIT} записей).
        </footer>
      </div>
    </div>
  );
};

export default VoiceClipsPage;
