/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { FlaskConical, Headphones, Mic, Square, Upload } from "lucide-react";
import { useMemo } from "react";

import { Alert, Button, Card } from "@/components/ui";
import {
  findAllMatches,
  type KeywordMatch,
} from "@/shared/voiceClips/keywordMatcher";

import type {
  RecognitionMode,
  UseVoiceClipsRecognitionResult,
} from "../useVoiceClipsRecognition";
import {
  formatLoadProgress,
  isTranscriptEmpty,
  transcriptWords,
} from "../voiceClipsUi";

export interface RecognitionMessage {
  kind: "success" | "info" | "error";
  text: string;
}

interface VoiceClipsRecognitionCardProperties {
  recognition: UseVoiceClipsRecognitionResult;
  phrases: string[];
  sensitivity: number;
  autoTriggerMessage: RecognitionMessage | undefined;
}

function highlightMapOf(matches: readonly KeywordMatch[]): Map<number, string> {
  const map = new Map<number, string>();
  for (const match of matches) {
    for (let index = match.startIndex; index <= match.endIndex; index += 1) {
      if (!map.has(index)) map.set(index, match.phrase);
    }
  }

  return map;
}

const modeButtonClass = (isSelected: boolean): string =>
  `inline-flex min-h-9 cursor-pointer items-center gap-2 rounded-md border px-3 py-1.5 text-sm font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none ${
    isSelected
      ? "border-[var(--site-border-accent)] bg-[var(--site-bg-accent)] text-white"
      : "border-[var(--site-border-primary)] bg-[var(--site-bg-primary)] text-[var(--site-text-secondary)] hover:text-[var(--site-text-primary)]"
  }`;

const VoiceClipsRecognitionCard: React.FC<
  VoiceClipsRecognitionCardProperties
> = ({ recognition, phrases, sensitivity, autoTriggerMessage }) => {
  const {
    mode,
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
    changeMode,
    startListening,
    startRecording,
    stopSession,
    processFile,
  } = recognition;

  const words = useMemo(() => transcriptWords(transcript), [transcript]);
  const matches = useMemo(
    () => findAllMatches(words, phrases, sensitivity),
    [words, phrases, sensitivity]
  );
  const highlighted = useMemo(() => highlightMapOf(matches), [matches]);
  const transcriptEmpty = useMemo(
    () => isTranscriptEmpty(transcript),
    [transcript]
  );

  const progressPercent =
    loadProgress?.totalBytes && loadProgress.totalBytes > 0
      ? Math.min(
          100,
          Math.round((loadProgress.loadedBytes / loadProgress.totalBytes) * 100)
        )
      : undefined;

  const hasSavedDeviceNotListed =
    selectedDeviceId.length > 0 &&
    microphones.every(device => device.deviceId !== selectedDeviceId);
  const isMicDisabled = Boolean(session);
  const isListeningActive = session?.kind === "listening";
  const isRecordingActive = session?.kind === "recording";
  const isFileProcessing = session?.kind === "file";
  const isAnyActive = Boolean(session);
  const phrasesEmpty = phrases.every(phrase => phrase.trim().length === 0);

  const modeButton = (
    target: RecognitionMode,
    label: string,
    icon: React.ReactNode
  ) => (
    <button
      type="button"
      aria-pressed={mode === target}
      onClick={() => changeMode(target)}
      className={modeButtonClass(mode === target)}
      data-testid={`voice-clips-mode-${target}`}
    >
      {icon}
      {label}
    </button>
  );

  return (
    <Card data-testid="voice-clips-recognition-card">
      <h2 className="m-0 text-[17px] font-semibold">
        Распознавание и проверка
      </h2>
      <p className="mt-2 mb-4 text-sm leading-relaxed text-[var(--site-text-secondary)]">
        Страница работает, пока открыта вкладка браузера. Микрофон доступен на
        HTTPS или localhost после разрешения браузера; звук обрабатывается
        локально и не покидает устройство.
      </p>

      <div className="flex flex-col gap-4">
        {!mediaDevicesAvailable && (
          <Alert
            variant="warning"
            showIcon
            role="alert"
            data-testid="voice-clips-no-media-devices"
            title="Микрофон недоступен"
            description="Браузер не поддерживает getUserMedia или страница открыта не по HTTPS. Откройте страницу по HTTPS или на localhost — запись и прослушивание с микрофона работать не будут."
          />
        )}

        <div>
          <label
            htmlFor="voice-clips-microphone"
            className="mb-1 block text-sm font-medium text-[var(--site-text-primary)]"
          >
            Микрофон
          </label>
          <select
            id="voice-clips-microphone"
            value={selectedDeviceId}
            onChange={event => selectMicrophone(event.currentTarget.value)}
            disabled={isMicDisabled || !mediaDevicesAvailable}
            aria-describedby="voice-clips-microphone-hint"
            className="w-full max-w-[420px] rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-primary)] px-3 py-2 text-sm text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] disabled:opacity-60"
          >
            <option value="">Системный по умолчанию</option>
            {hasSavedDeviceNotListed && (
              <option value={selectedDeviceId}>Сохранённый микрофон</option>
            )}
            {microphones.map(device => (
              <option key={device.deviceId} value={device.deviceId}>
                {device.label}
              </option>
            ))}
          </select>
          <p
            id="voice-clips-microphone-hint"
            className="mt-1.5 mb-0 text-xs text-[var(--site-text-secondary)]"
          >
            {microphones.length === 0
              ? "Список устройств появится после первого запуска микрофона. Выбор запоминается в этом браузере."
              : "Выбор запоминается в этом браузере и блокируется на время активной записи или прослушивания."}
          </p>
        </div>

        <div
          className="flex flex-wrap items-center gap-2"
          role="group"
          aria-label="Режим распознавания"
        >
          {modeButton(
            "listen",
            "Прослушивание",
            <Headphones size={15} aria-hidden="true" />
          )}
          {modeButton(
            "check",
            "Проверка",
            <FlaskConical size={15} aria-hidden="true" />
          )}
        </div>

        <div
          className="rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] px-3 py-2.5"
          aria-live="polite"
        >
          <p
            role="status"
            aria-live="polite"
            className="m-0 text-sm font-medium text-[var(--site-text-primary)]"
            data-testid="voice-clips-status"
          >
            {statusText}
          </p>
          {loadProgress && (
            <div className="mt-2">
              <p className="m-0 text-xs text-[var(--site-text-secondary)]">
                {formatLoadProgress(loadProgress)}
              </p>
              <progress
                className="mt-1 h-2 w-full"
                max={100}
                value={progressPercent}
                aria-label="Загрузка модели распознавания"
              />
            </div>
          )}
          {isFileProcessing && fileProgress !== undefined && (
            <div className="mt-2">
              <p className="m-0 text-xs text-[var(--site-text-secondary)]">
                Обработка файла… {fileProgress}%
              </p>
              <progress
                className="mt-1 h-2 w-full"
                max={100}
                value={fileProgress}
                aria-label="Обработка файла"
              />
            </div>
          )}
        </div>

        {notice && (
          <Alert
            variant="warning"
            showIcon
            role="status"
            data-testid="voice-clips-notice"
            description={notice}
          />
        )}

        {error && (
          <Alert
            variant="danger"
            showIcon
            role="alert"
            data-testid="voice-clips-recognition-error"
            title="Ошибка распознавания"
            description={error}
          />
        )}

        {mode === "listen" ? (
          <section
            aria-labelledby="voice-clips-listen-heading"
            data-testid="voice-clips-listen-panel"
          >
            <h3
              id="voice-clips-listen-heading"
              className="m-0 text-sm font-semibold text-[var(--site-text-primary)]"
            >
              Прослушивание
            </h3>
            <p className="mt-1 mb-3 text-sm leading-relaxed text-[var(--site-text-secondary)]">
              Локальное распознавание речи и автоматическое создание клипа
              Twitch при совпадении с сохранённой фразой. Повторный триггер
              ограничен серверным кулдауном.
            </p>

            {phrasesEmpty && (
              <Alert
                className="mb-3"
                variant="warning"
                showIcon
                role="status"
                data-testid="voice-clips-empty-phrases-warning"
                title="Ключевые фразы не заданы"
                description="Прослушивание не запустится, пока в настройках нет ни одной фразы. Добавьте фразы и сохраните настройки."
              />
            )}

            <div className="flex flex-wrap items-center gap-2">
              {isListeningActive ? (
                <Button
                  type="primary"
                  variant="danger"
                  onClick={stopSession}
                  icon={<Square size={14} aria-hidden="true" />}
                >
                  {session?.phase === "loading"
                    ? "Остановить запуск"
                    : "Остановить прослушивание"}
                </Button>
              ) : (
                <Button
                  type="primary"
                  onClick={() => void startListening()}
                  disabled={!mediaDevicesAvailable || isAnyActive}
                  icon={<Headphones size={15} aria-hidden="true" />}
                >
                  Начать прослушивание
                </Button>
              )}
            </div>

            {autoTriggerMessage && (
              <Alert
                className="mt-3"
                variant={
                  autoTriggerMessage.kind === "error" ? "danger" : "success"
                }
                showIcon
                role={autoTriggerMessage.kind === "error" ? "alert" : "status"}
                data-testid="voice-clips-auto-trigger-message"
                description={autoTriggerMessage.text}
              />
            )}
          </section>
        ) : (
          <section
            aria-labelledby="voice-clips-check-heading"
            data-testid="voice-clips-check-panel"
          >
            <h3
              id="voice-clips-check-heading"
              className="m-0 text-sm font-semibold text-[var(--site-text-primary)]"
            >
              Проверка распознавания
            </h3>
            <p className="mt-1 mb-3 text-sm leading-relaxed text-[var(--site-text-secondary)]">
              Тестовый режим: живой транскрипт и подсветка найденных фраз по
              сохранённым настройкам. Клипы не создаются, запросы к кулдауну не
              отправляются.
            </p>

            {phrasesEmpty && (
              <Alert
                className="mb-3"
                variant="info"
                showIcon
                role="status"
                data-testid="voice-clips-check-empty-phrases"
                title="Ключевые фразы не заданы"
                description="Транскрипт будет распознан, но совпадения не будут подсвечиваться."
              />
            )}

            <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
              <div className="rounded-md border border-[var(--site-border-primary)] p-3">
                <h4 className="m-0 text-sm font-medium text-[var(--site-text-primary)]">
                  Запись с микрофона
                </h4>
                <p className="mt-1 mb-3 text-xs leading-relaxed text-[var(--site-text-secondary)]">
                  Запись с выбранного микрофона с живым транскриптом. Нажмите
                  «Остановить запись» по окончании.
                </p>
                <div className="flex flex-wrap items-center gap-2">
                  {isRecordingActive ? (
                    <Button
                      type="primary"
                      variant="danger"
                      size="sm"
                      onClick={stopSession}
                      icon={<Square size={13} aria-hidden="true" />}
                    >
                      {session?.phase === "loading"
                        ? "Остановить запуск"
                        : "Остановить запись"}
                    </Button>
                  ) : (
                    <Button
                      type="primary"
                      size="sm"
                      onClick={() => void startRecording()}
                      disabled={!mediaDevicesAvailable || isAnyActive}
                      icon={<Mic size={14} aria-hidden="true" />}
                    >
                      Начать запись
                    </Button>
                  )}
                </div>
              </div>

              <div className="rounded-md border border-[var(--site-border-primary)] p-3">
                <h4 className="m-0 text-sm font-medium text-[var(--site-text-primary)]">
                  Загрузка файла
                </h4>
                <p className="mt-1 mb-2 text-xs leading-relaxed text-[var(--site-text-secondary)]">
                  Аудио или видео декодируется локально в 16 кГц и
                  обрабатывается порциями, не блокируя интерфейс.
                </p>
                <label
                  htmlFor="voice-clips-file"
                  className="mb-1 block text-xs font-medium text-[var(--site-text-primary)]"
                >
                  Аудио или видео файл
                </label>
                <input
                  id="voice-clips-file"
                  type="file"
                  accept="audio/*,video/*"
                  disabled={isAnyActive}
                  onChange={event => {
                    const file = event.currentTarget.files?.[0];
                    if (file) void processFile(file);
                  }}
                  className="block w-full cursor-pointer text-xs text-[var(--site-text-secondary)] file:mr-2 file:cursor-pointer file:rounded-md file:border file:border-[var(--site-border-primary)] file:bg-[var(--site-bg-primary)] file:px-2.5 file:py-1.5 file:text-xs file:font-medium file:text-[var(--site-text-primary)] disabled:cursor-not-allowed disabled:opacity-60"
                />
                {isFileProcessing && (
                  <div className="mt-2">
                    <Button
                      type="default"
                      variant="outline-secondary"
                      size="sm"
                      onClick={stopSession}
                      icon={<Square size={13} aria-hidden="true" />}
                    >
                      Остановить обработку
                    </Button>
                  </div>
                )}
                {!isFileProcessing && (
                  <p className="mt-1.5 mb-0 flex items-center gap-1 text-xs text-[var(--site-text-secondary)]">
                    <Upload size={12} aria-hidden="true" />
                    Поддерживаются форматы, которые декодирует браузер.
                  </p>
                )}
              </div>
            </div>
          </section>
        )}

        <section aria-labelledby="voice-clips-transcript-heading">
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h3
              id="voice-clips-transcript-heading"
              className="m-0 text-sm font-semibold text-[var(--site-text-primary)]"
            >
              Транскрипт
            </h3>
            {mode === "check" && words.length > 0 && (
              <span
                className="text-xs text-[var(--site-text-secondary)]"
                data-testid="voice-clips-match-count"
              >
                Найдено совпадений: {matches.length}
              </span>
            )}
          </div>
          <div
            role="log"
            aria-live="polite"
            aria-label="Живой транскрипт"
            data-testid="voice-clips-transcript"
            className="mt-2 min-h-[96px] rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-3 text-[15px] leading-relaxed whitespace-pre-wrap text-[var(--site-text-primary)]"
          >
            {transcriptEmpty ? (
              <span className="text-sm text-[var(--site-text-secondary)]">
                Здесь появится распознанная речь.
              </span>
            ) : (
              words.map((word, index) => {
                const matchedPhrase = highlighted.get(index);
                const separator = index > 0 && !word.join ? " " : "";
                const text = `${separator}${word.text}`;

                if (matchedPhrase) {
                  return (
                    <mark
                      key={`${index}-${word.text}`}
                      data-matched-phrase={matchedPhrase}
                      title={`Совпадение: ${matchedPhrase}`}
                      className="rounded bg-[var(--site-bg-warning)]/25 px-0.5 text-[var(--site-text-primary)]"
                    >
                      {text}
                    </mark>
                  );
                }

                return <span key={`${index}-${word.text}`}>{text}</span>;
              })
            )}
          </div>
        </section>
      </div>
    </Card>
  );
};

export default VoiceClipsRecognitionCard;
