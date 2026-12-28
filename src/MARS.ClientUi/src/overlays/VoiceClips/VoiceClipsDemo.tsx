/* eslint-disable unicorn/filename-case -- каталог оверлея назван по компоненту, как остальные оверлеи */
import { Mic, Square } from "lucide-react";
import { useMemo } from "react";

import {
  formatLoadProgress,
  isTranscriptEmpty,
  transcriptWords,
} from "@/pages/VoiceClipsPage/voiceClipsUi";

import { useVoiceClipsDemo } from "./useVoiceClipsDemo";
import styles from "./VoiceClipsDemo.module.scss";

const LANGUAGE_OPTIONS = [
  { value: "ru", label: "Русский" },
  { value: "en", label: "English" },
] as const;

export default function VoiceClipsDemo() {
  const {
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
  } = useVoiceClipsDemo();

  const words = useMemo(() => transcriptWords(transcript), [transcript]);
  const transcriptEmpty = useMemo(
    () => isTranscriptEmpty(transcript),
    [transcript]
  );
  const isActive = phase !== "idle";
  const progressPercent =
    loadProgress?.totalBytes && loadProgress.totalBytes > 0
      ? Math.min(
          100,
          Math.round((loadProgress.loadedBytes / loadProgress.totalBytes) * 100)
        )
      : undefined;

  return (
    <section
      className={styles.card}
      aria-labelledby="voice-clips-demo-heading"
      data-testid="voice-clips-demo"
    >
      <header>
        <h2 id="voice-clips-demo-heading" className={styles.title}>
          Распознавание голоса
        </h2>
        <p className={styles.description}>
          Локальное распознавание речи tinyasr прямо в браузере: звук с
          микрофона обрабатывается на устройстве, запросы к серверу не
          отправляются, клипы не создаются.
        </p>
      </header>

      <div className={styles.controls}>
        <div className={styles.field}>
          <label className={styles.label} htmlFor="voice-clips-demo-language">
            Язык распознавания
          </label>
          <select
            id="voice-clips-demo-language"
            className={styles.select}
            value={language}
            onChange={event =>
              setLanguage(event.currentTarget.value === "en" ? "en" : "ru")
            }
            data-testid="voice-clips-demo-language"
          >
            {LANGUAGE_OPTIONS.map(option => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        </div>

        {isActive ? (
          <button
            type="button"
            className={`${styles.button} ${styles.stopButton}`}
            onClick={stop}
            data-testid="voice-clips-demo-toggle"
          >
            <Square size={14} aria-hidden="true" />
            Остановить запись
          </button>
        ) : (
          <button
            type="button"
            className={styles.button}
            onClick={() => void start()}
            disabled={!mediaDevicesAvailable}
            data-testid="voice-clips-demo-toggle"
          >
            <Mic size={15} aria-hidden="true" />
            Начать запись
          </button>
        )}
      </div>

      <p className={styles.hint}>
        Смена языка во время записи перезапускает распознавание с новым языком.
      </p>

      {!mediaDevicesAvailable && (
        <p
          className={styles.warning}
          role="alert"
          data-testid="voice-clips-demo-media-warning"
        >
          Микрофон недоступен: браузер не поддерживает getUserMedia или страница
          открыта не по HTTPS. Откройте страницу по HTTPS или на localhost.
        </p>
      )}

      <div className={styles.status}>
        <p
          role="status"
          aria-live="polite"
          className={styles.statusText}
          data-testid="voice-clips-demo-status"
        >
          {statusText}
        </p>
        {loadProgress && (
          <div>
            <p className={styles.progressLabel}>
              {formatLoadProgress(loadProgress)}
            </p>
            <progress
              className={styles.progress}
              max={100}
              value={progressPercent}
              aria-label="Загрузка модели распознавания"
            />
          </div>
        )}
      </div>

      {error && (
        <p
          className={styles.error}
          role="alert"
          data-testid="voice-clips-demo-error"
        >
          {error}
        </p>
      )}

      <section aria-labelledby="voice-clips-demo-transcript-heading">
        <h3
          id="voice-clips-demo-transcript-heading"
          className={styles.transcriptHeading}
        >
          Транскрипт
        </h3>
        <div
          role="log"
          aria-live="polite"
          aria-label="Живой транскрипт"
          className={styles.transcript}
          data-testid="voice-clips-demo-transcript"
        >
          {transcriptEmpty ? (
            <span className={styles.placeholder}>
              Здесь появится распознанная речь.
            </span>
          ) : (
            words.map((word, index) => {
              const separator = index > 0 && !word.join ? " " : "";

              return (
                <span key={`${index}-${word.text}`}>
                  {`${separator}${word.text}`}
                </span>
              );
            })
          )}
        </div>
      </section>
    </section>
  );
}
