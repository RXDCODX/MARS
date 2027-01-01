import {
  Music,
  Pause,
  Play,
  Plus,
  SkipBack,
  SkipForward,
  Square,
  Video,
  VideoOff,
  Volume2,
  VolumeX,
} from "lucide-react";
import { useCallback, useMemo } from "react";

import { PlayerStateVideoStateEnum } from "@/shared/api";
import { assetUrl } from "@/shared/utils/publicAsset";

import { BrowserTrackBadge } from "../../../shared";
import { AddTrackModal } from "../../Classic/PlayerToolbar/AddTrackModal";
import { useAddTrackModalStore } from "../../Classic/PlayerToolbar/stores/useAddTrackModalStore";
import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import {
  usePlayerQueueSnapshot,
  usePlayerTransport,
  useQueueCommands,
  useQueueWaitLabels,
  useSeekableProgress,
} from "../../hooks";
import { formatDuration, getAuthorsString } from "../../utils";
import { HudQueueStream } from "./HudQueueStream";
import styles from "./SoundRequestPlayerHud.module.scss";

const YOUTUBE_ICON = assetUrl("icons/providers/youtube.svg");

const SPECTRUM_SIZE = 64;

/**
 * Спектр по треку.
 *
 * Сервер не отдаёт звук, поэтому полосы строятся детерминированно от id
 * трека: это шкала, по которой ползёт проигранная часть, а не картинка
 * «настоящего» спектра.
 */
const buildSpectrum = (seed: string): number[] => {
  let hash = 7;

  for (let index = 0; index < seed.length; index += 1) {
    hash = (hash * 33 + seed.charCodeAt(index)) % 65_536;
  }

  return Array.from({ length: SPECTRUM_SIZE }, (_, index) => {
    const value = Math.abs(
      Math.sin((hash % 61) + index * 0.6) * Math.cos(index * 0.31)
    );
    return 0.18 + value * 0.82;
  });
};

/**
 * Раскладка «Cyberpunk HUD».
 *
 * Пульт как интерфейс терминала в шлеме: срезанные углы панелей, неоновая
 * обводка, скан-линии, моно-шрифт и статусные строки. Очередь — «поток
 * запросов» справа, передача — по центру.
 */
export function SoundRequestPlayerHud() {
  const openAddTrackModal = useAddTrackModalStore(state => state.open);

  const transport = usePlayerTransport();
  const seekHandlers = useSeekableProgress(
    transport.durationSeconds,
    () => transport.progressRatio,
    transport.isBrowserTrack
  );
  const waitFor = useQueueWaitLabels();
  const queueSnapshot = usePlayerQueueSnapshot();
  const {
    handleDeleteFromQueue,
    handlePlayNow,
    handleMoveUp,
    handleMoveDown,
    deletingId,
    playingNowId,
  } = useQueueCommands();

  const {
    currentTrack,
    currentQueueItem,
    isPlaying,
    isPaused,
    isMuted,
    videoState,
    volume,
    loading,
    actions,
    elapsedLabel,
    durationLabel,
    progressRatio,
    elapsedSeconds,
    durationSeconds,
    isBrowserTrack,
    browserTrack,
    trackControlsDisabled,
  } = transport;

  const controlsDisabled = loading || !actions;
  const progressAriaText =
    browserTrack && !browserTrack.hasDuration
      ? elapsedLabel
      : `${elapsedLabel} из ${durationLabel}`;
  const spectrum = useMemo(
    () => buildSpectrum(currentTrack?.id ?? "empty"),
    [currentTrack?.id]
  );

  const handleVolumeChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      actions?.handleVolumeChange(Number(event.target.value));
    },
    [actions]
  );

  const modeLabel =
    videoState === PlayerStateVideoStateEnum.NoVideo
      ? "NO-VIDEO"
      : videoState === PlayerStateVideoStateEnum.AudioOnly
        ? "AUDIO-ONLY"
        : "VIDEO";
  const linkLabel = isPlaying ? "LINK ACTIVE" : isPaused ? "HOLD" : "IDLE";
  const nextTrack = queueSnapshot.upNext[0];

  return (
    <div className={styles.root} data-testid="sr-layout-hud">
      <span className={styles.scanlines} aria-hidden="true" />
      <span className={styles.scanBeam} aria-hidden="true" />
      <span
        className={`${styles.corner} ${styles.cornerTl}`}
        aria-hidden="true"
      />
      <span
        className={`${styles.corner} ${styles.cornerTr}`}
        aria-hidden="true"
      />
      <span
        className={`${styles.corner} ${styles.cornerBl}`}
        aria-hidden="true"
      />
      <span
        className={`${styles.corner} ${styles.cornerBr}`}
        aria-hidden="true"
      />

      <header className={styles.statusBar}>
        <span className={styles.sysTag}>SYS://SOUND-REQUEST</span>
        <span
          className={`${styles.linkTag} ${isPlaying ? styles.linkLive : ""}`}
        >
          {linkLabel}
        </span>
        <span className={styles.statusMeta}>
          QUEUE {String(queueSnapshot.queuedCount).padStart(2, "0")} ·{" "}
          {queueSnapshot.totalDurationLabel} · VOL {Math.round(volume)}%
        </span>
        <button
          type="button"
          className={styles.addButton}
          onClick={openAddTrackModal}
        >
          <Plus size={14} aria-hidden="true" />
          INJECT TRACK
        </button>
      </header>

      <div className={styles.grid}>
        <section
          className={`${styles.panel} ${styles.targetPanel}`}
          aria-label="Цель"
        >
          <h2 className={styles.panelLabel}>TARGET</h2>

          <div className={styles.targetArt}>
            {currentTrack?.artworkUrl ? (
              <img src={currentTrack.artworkUrl} alt="" />
            ) : (
              <span className={styles.targetEmpty} aria-hidden="true">
                <Music size={38} />
              </span>
            )}
            <span className={styles.targetTag}>
              {currentQueueItem ? (
                <RequesterInline
                  displayName={currentQueueItem.requestedByDisplayName}
                  twitchId={currentQueueItem.requestedByTwitchId}
                  waitLabel={waitFor(currentQueueItem)}
                />
              ) : browserTrack ? (
                browserTrack.badgeLabel
              ) : (
                "no-requester"
              )}
            </span>
          </div>

          <h1
            className={styles.title}
            data-text={currentTrack?.trackName ?? ""}
          >
            {currentTrack?.trackName ?? "НЕТ СИГНАЛА"}
          </h1>
          <p className={styles.authors}>
            {browserTrack
              ? browserTrack.subtitle
              : currentTrack
                ? getAuthorsString(currentTrack.authors)
                : "добавьте трек в поток"}
          </p>
          {browserTrack ? (
            <BrowserTrackBadge
              view={browserTrack}
              className={styles.platformBadge}
            />
          ) : (
            <TrackPlatformBadge
              track={currentTrack}
              className={styles.platformBadge}
            />
          )}

          <dl className={styles.readouts}>
            <div>
              <dt>ДЛИНА</dt>
              <dd>{durationLabel}</dd>
            </div>
            <div>
              <dt>ПРОЙДЕНО</dt>
              <dd>
                {isBrowserTrack && browserTrack && !browserTrack.hasDuration
                  ? "—"
                  : `${Math.round(progressRatio * 100)}%`}
              </dd>
            </div>
            <div>
              <dt>РЕЖИМ</dt>
              <dd>{modeLabel}</dd>
            </div>
          </dl>
        </section>

        <section
          className={`${styles.panel} ${styles.transmitPanel}`}
          aria-label="Передача"
        >
          <div className={styles.panelHeader}>
            <h2 className={styles.panelLabel}>TRANSMISSION</h2>
            <span className={styles.panelValue}>
              {browserTrack
                ? browserTrack.timeLabel
                : `${elapsedLabel} / ${durationLabel}`}
            </span>
          </div>

          <div className={styles.spectrum} aria-hidden="true">
            {spectrum.map((height, index) => (
              <span
                key={index}
                className={`${styles.spectrumBar} ${
                  (index + 1) / spectrum.length <= progressRatio
                    ? styles.spectrumBarOn
                    : ""
                }`}
                style={{ height: `${Math.round(height * 100)}%` }}
              />
            ))}
          </div>

          <div
            className={styles.progress}
            role="progressbar"
            tabIndex={isBrowserTrack ? -1 : 0}
            aria-disabled={isBrowserTrack || undefined}
            {...seekHandlers}
            aria-label="Прогресс трека"
            aria-valuemin={0}
            aria-valuemax={durationSeconds}
            aria-valuenow={elapsedSeconds}
            aria-valuetext={progressAriaText}
          >
            <span
              className={styles.progressFill}
              style={{ width: `${Math.round(progressRatio * 100)}%` }}
            />
          </div>

          <div className={styles.transport}>
            <button
              type="button"
              className={styles.hudButton}
              onClick={() => actions?.handlePlayPrevious()}
              disabled={trackControlsDisabled}
              aria-label="Предыдущий трек"
              title="Предыдущий трек"
            >
              <SkipBack size={18} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={`${styles.hudButton} ${styles.hudButtonPrimary}`}
              onClick={() => actions?.handleTogglePlayPause()}
              disabled={trackControlsDisabled}
              aria-label={isPlaying ? "Пауза" : "Воспроизвести"}
              title={isPlaying ? "Пауза" : "Воспроизвести"}
            >
              {isPlaying ? (
                <Pause size={22} aria-hidden="true" />
              ) : (
                <Play size={22} aria-hidden="true" />
              )}
            </button>
            <button
              type="button"
              className={styles.hudButton}
              onClick={() => actions?.handleStop()}
              disabled={trackControlsDisabled}
              aria-label="Остановить"
              title="Остановить"
            >
              <Square size={16} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={styles.hudButton}
              onClick={() => actions?.handleSkip()}
              disabled={trackControlsDisabled}
              aria-label="Следующий трек"
              title="Следующий трек"
            >
              <SkipForward size={18} aria-hidden="true" />
            </button>
          </div>

          <div className={styles.nextReadout}>
            <span className={styles.nextLabel}>NEXT</span>
            <span className={styles.nextValue}>
              {nextTrack
                ? `${nextTrack.track?.trackName} · ${formatDuration(
                    nextTrack.track?.duration ?? "PT0S"
                  )}`
                : "поток пуст"}
            </span>
            <TrackPlatformBadge
              track={nextTrack?.track}
              className={styles.platformBadge}
            />
          </div>

          <div className={styles.consoleRow}>
            <button
              type="button"
              className={styles.hudButton}
              onClick={() => actions?.handleMute()}
              disabled={controlsDisabled}
              aria-label={isMuted ? "Включить звук" : "Выключить звук"}
              aria-pressed={isMuted}
            >
              {isMuted ? (
                <VolumeX size={16} aria-hidden="true" />
              ) : (
                <Volume2 size={16} aria-hidden="true" />
              )}
            </button>
            <label className={styles.volumeSlider}>
              <span className={styles.srOnly}>Громкость</span>
              <input
                type="range"
                min={0}
                max={100}
                step={1}
                value={volume}
                onChange={handleVolumeChange}
                disabled={controlsDisabled}
              />
            </label>
            <button
              type="button"
              className={styles.hudButton}
              onClick={() => actions?.handleToggleVideoState()}
              disabled={trackControlsDisabled}
              aria-label={`Режим показа: ${modeLabel}. Переключить`}
            >
              {videoState === PlayerStateVideoStateEnum.NoVideo ? (
                <VideoOff size={16} aria-hidden="true" />
              ) : (
                <Video size={16} aria-hidden="true" />
              )}
              {modeLabel}
            </button>
            <button
              type="button"
              className={`${styles.hudButton} ${styles.providerButton}`}
              onClick={openAddTrackModal}
              title="Заказать трек с YouTube"
              data-testid="button-youtube-add-track"
            >
              <img src={YOUTUBE_ICON} alt="" aria-hidden="true" />
              YOUTUBE
            </button>
          </div>
        </section>

        <section
          className={`${styles.panel} ${styles.streamPanel}`}
          aria-label="Поток запросов"
        >
          <div className={styles.panelHeader}>
            <h2 className={styles.panelLabel}>QUEUE STREAM</h2>
            <span className={styles.panelValue}>
              {String(queueSnapshot.queuedCount).padStart(2, "0")}
            </span>
          </div>

          <HudQueueStream
            items={queueSnapshot.upNext}
            deletingId={deletingId}
            playingNowId={playingNowId}
            onDelete={handleDeleteFromQueue}
            onPlayNow={handlePlayNow}
            onMoveUp={handleMoveUp}
            onMoveDown={handleMoveDown}
          />
        </section>
      </div>

      <AddTrackModal />
    </div>
  );
}
