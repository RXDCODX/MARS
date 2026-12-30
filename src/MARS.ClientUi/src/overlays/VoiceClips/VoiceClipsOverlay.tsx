/* eslint-disable unicorn/filename-case -- каталог оверлея назван по компоненту, как остальные оверлеи */
import { useCooldownRemaining } from "@/pages/VoiceClipsPage/useCooldownRemaining";
import {
  formatDuration,
  isTranscriptEmpty,
  transcriptWords,
} from "@/pages/VoiceClipsPage/voiceClipsUi";

import {
  useVoiceClipsOverlay,
  type UseVoiceClipsOverlayResult,
} from "./useVoiceClipsOverlay";
import styles from "./VoiceClipsOverlay.module.scss";
import {
  activeOverlayPhrases,
  isVoiceClipsOverlayDebug,
  overlayLanguageLabel,
  overlayTriggerStatusLabel,
} from "./voiceClipsOverlayUi";

const VoiceClipsDebugPanel: React.FC<{
  overlay: UseVoiceClipsOverlayResult;
}> = ({ overlay }) => {
  const remainingSeconds = useCooldownRemaining(overlay.cooldownDeadline);
  const transcriptText = transcriptWords(overlay.transcript)
    .map(word => word.text)
    .join(" ");
  const transcriptEmpty = isTranscriptEmpty(overlay.transcript);
  const savedPhrases = activeOverlayPhrases(overlay.settings?.phrases ?? []);
  const hasUnlistedDevice =
    overlay.selectedDeviceId.length > 0 &&
    overlay.microphones.every(
      device => device.deviceId !== overlay.selectedDeviceId
    );
  const lastTrigger = overlay.lastTrigger;

  return (
    <aside className={styles.panel} aria-label="Отладка голосовых клипов">
      <header className={styles.header}>
        <h2 className={styles.title}>Голосовые клипы</h2>
        <span className={styles.badge}>OBS · debug</span>
        {overlay.isPaused ? (
          <span
            className={styles.badge}
            data-testid="voice-clips-overlay-paused"
          >
            Пауза
          </span>
        ) : undefined}
      </header>

      <section className={styles.section}>
        <span className={styles.label}>Статус</span>
        <p
          className={styles.status}
          data-kind={overlay.status.kind}
          role="status"
          aria-live="polite"
        >
          {overlay.status.text}
        </p>
        {overlay.settingsError && overlay.settings ? (
          <p className={styles.error}>{overlay.settingsError}</p>
        ) : undefined}
      </section>

      <section className={styles.section}>
        <label
          className={styles.label}
          htmlFor="voice-clips-overlay-microphone"
        >
          Микрофон
        </label>
        <select
          id="voice-clips-overlay-microphone"
          className={styles.select}
          value={overlay.selectedDeviceId}
          onChange={event =>
            overlay.selectMicrophone(event.currentTarget.value)
          }
        >
          <option value="">Системный по умолчанию</option>
          {hasUnlistedDevice ? (
            <option value={overlay.selectedDeviceId}>
              Сохранённый микрофон
            </option>
          ) : undefined}
          {overlay.microphones
            .filter(device => device.deviceId.length > 0)
            .map(device => (
              <option key={device.deviceId} value={device.deviceId}>
                {device.label}
              </option>
            ))}
        </select>
      </section>

      <section className={styles.section}>
        <span className={styles.label}>Транскрипт</span>
        <p className={styles.transcript} aria-live="polite">
          {transcriptEmpty ? "Пока ничего не распознано." : transcriptText}
        </p>
      </section>

      <section className={styles.section}>
        <span className={styles.label}>Настройки</span>
        {overlay.settings ? (
          <>
            <dl className={styles.meta}>
              <div className={styles.metaItem}>
                <dt>Язык</dt>
                <dd>{overlayLanguageLabel(overlay.settings.language)}</dd>
              </div>
              <div className={styles.metaItem}>
                <dt>Чувствительность</dt>
                <dd>{overlay.settings.sensitivity}</dd>
              </div>
            </dl>
            {savedPhrases.length > 0 ? (
              <ul className={styles.phrases} aria-label="Сохранённые фразы">
                {savedPhrases.map((phrase, index) => (
                  <li key={`${phrase}-${index}`} className={styles.phrase}>
                    {phrase}
                  </li>
                ))}
              </ul>
            ) : (
              <p className={styles.muted}>Фразы не заданы.</p>
            )}
          </>
        ) : (
          <p className={styles.muted}>Настройки ещё не загружены.</p>
        )}
      </section>

      <section className={styles.section}>
        <span className={styles.label}>Последний триггер</span>
        {lastTrigger ? (
          <div className={styles.trigger}>
            <p className={styles.triggerPhrase}>
              Фраза: «{lastTrigger.phrase}»
            </p>
            <p className={styles.triggerStatus} data-kind={lastTrigger.status}>
              Статус: {overlayTriggerStatusLabel(lastTrigger.status)}
            </p>
            {lastTrigger.message ? (
              <p className={styles.note}>{lastTrigger.message}</p>
            ) : undefined}
            {lastTrigger.clipUrl ? (
              <a
                className={styles.link}
                href={lastTrigger.clipUrl}
                target="_blank"
                rel="noreferrer"
              >
                Открыть клип
              </a>
            ) : undefined}
            {lastTrigger.editUrl ? (
              <a
                className={styles.link}
                href={lastTrigger.editUrl}
                target="_blank"
                rel="noreferrer"
              >
                Редактировать клип
              </a>
            ) : undefined}
          </div>
        ) : (
          <p className={styles.muted}>Триггеров ещё не было.</p>
        )}
        <p className={styles.cooldown}>
          Кулдаун:{" "}
          {remainingSeconds > 0
            ? formatDuration(remainingSeconds)
            : "не активен"}
        </p>
      </section>
    </aside>
  );
};

const VoiceClipsOverlay: React.FC = () => {
  const debug = isVoiceClipsOverlayDebug();
  const overlay = useVoiceClipsOverlay({ debug });

  // eslint-disable-next-line unicorn/no-null -- обычный режим не рендерит DOM
  if (!debug) return null;

  return <VoiceClipsDebugPanel overlay={overlay} />;
};

export default VoiceClipsOverlay;
