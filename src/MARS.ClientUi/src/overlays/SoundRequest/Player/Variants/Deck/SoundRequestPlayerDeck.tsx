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
  useSeekableProgress,
} from "../../hooks";
import { useQueueWaitLabels } from "../../hooks";
import { formatDuration, getAuthorsString } from "../../utils";
import { DeckCueList } from "./DeckCueList";
import styles from "./SoundRequestPlayerDeck.module.scss";

const YOUTUBE_ICON = assetUrl("icons/providers/youtube.svg");

const RING_RADIUS = 92;
const RING_CIRCUMFERENCE = 2 * Math.PI * RING_RADIUS;

/**
 * Форма волны по треку.
 *
 * Настоящей волны у пульта нет: сервер не отдаёт сэмплы. Полосы строятся
 * детерминированно от id трека, чтобы картинка не дёргалась при ререндере, и
 * служат только шкалой, по которой ползёт бегунок прогресса.
 */
const buildWaveform = (seed: string, barCount = 56): number[] => {
  let hash = 0;

  for (let index = 0; index < seed.length; index += 1) {
    hash = (hash * 31 + seed.charCodeAt(index)) % 100_000;
  }

  return Array.from({ length: barCount }, (_, index) => {
    const value = Math.sin((hash % 97) + index * 1.7) * Math.cos(index * 0.9);
    return 0.25 + Math.abs(value) * 0.75;
  });
};

/**
 * Раскладка «DJ Console».
 *
 * Пульт выглядит и читается как микшер: два дека, крупный круговой прогресс,
 * вертикальный фейдер громкости, шкала волны, моно-шрифт и плотная сетка
 * подписей. Очередь — список подсказок (cue list) под деками.
 */
export function SoundRequestPlayerDeck() {
  const openAddTrackModal = useAddTrackModalStore(state => state.open);

  const transport = usePlayerTransport();
  const waitFor = useQueueWaitLabels();
  const seekHandlers = useSeekableProgress(
    transport.durationSeconds,
    () => transport.progressRatio,
    transport.isBrowserTrack
  );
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
  const nextTrack = queueSnapshot.upNext[0];
  const waveform = useMemo(
    () => buildWaveform(currentTrack?.id ?? "empty"),
    [currentTrack?.id]
  );

  const handleVolumeChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      actions?.handleVolumeChange(Number(event.target.value));
    },
    [actions]
  );

  const videoStateLabel =
    videoState === PlayerStateVideoStateEnum.NoVideo
      ? "NO VIDEO"
      : videoState === PlayerStateVideoStateEnum.AudioOnly
        ? "AUDIO"
        : "VIDEO";

  const deckStateLabel = isPlaying ? "PLAY" : isPaused ? "PAUSE" : "STOP";

  return (
    <div className={styles.root} data-testid="sr-layout-deck">
      <header className={styles.topBar}>
        <div className={styles.brand}>
          <span className={styles.brandMark} aria-hidden="true">
            ▮▮
          </span>
          <span className={styles.brandName}>SR CONSOLE</span>
          <span className={styles.brandVersion}>MK II</span>
        </div>

        <div className={styles.meters} aria-hidden="true">
          <span
            className={`${styles.meter} ${isPlaying ? styles.meterLive : ""}`}
          />
          <span
            className={`${styles.meter} ${isPlaying ? styles.meterLive : ""}`}
          />
          <span
            className={`${styles.meter} ${isPlaying ? styles.meterLive : ""}`}
          />
        </div>

        <div className={styles.topActions}>
          <button
            type="button"
            className={styles.providerButton}
            onClick={openAddTrackModal}
            title="Заказать трек с YouTube"
            data-testid="button-youtube-add-track"
          >
            <img src={YOUTUBE_ICON} alt="" aria-hidden="true" />
            YOUTUBE
          </button>
          <button
            type="button"
            className={styles.addButton}
            onClick={openAddTrackModal}
          >
            <Plus size={15} aria-hidden="true" />
            ADD
          </button>
        </div>
      </header>

      <div className={styles.decks}>
        <section
          className={`${styles.deck} ${styles.deckA}`}
          aria-label="Дек A"
        >
          <header className={styles.deckHeader}>
            <span className={styles.deckTag}>DECK A</span>
            <span
              className={`${styles.deckState} ${isPlaying ? styles.deckStateLive : ""}`}
            >
              {deckStateLabel}
            </span>
          </header>

          <div className={styles.ringWrap}>
            <svg
              className={styles.ring}
              viewBox="0 0 200 200"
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
              <circle
                className={styles.ringTrack}
                cx="100"
                cy="100"
                r={RING_RADIUS}
              />
              <circle
                className={styles.ringFill}
                cx="100"
                cy="100"
                r={RING_RADIUS}
                strokeDasharray={RING_CIRCUMFERENCE}
                strokeDashoffset={
                  RING_CIRCUMFERENCE * (1 - Math.min(progressRatio, 1))
                }
              />
            </svg>

            <div className={styles.ringCenter}>
              <span className={styles.ringCover}>
                {currentTrack?.artworkUrl ? (
                  <img src={currentTrack.artworkUrl} alt="" />
                ) : (
                  <Music size={28} aria-hidden="true" />
                )}
              </span>
              <span className={styles.ringTime}>{elapsedLabel}</span>
            </div>
          </div>

          <div className={styles.deckMeta}>
            <h1 className={styles.title}>
              {currentTrack?.trackName ?? "Нет трека"}
            </h1>
            <p className={styles.subtitle}>
              {browserTrack
                ? browserTrack.subtitle
                : currentTrack
                  ? getAuthorsString(currentTrack.authors)
                  : "Добавьте трек в очередь"}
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
            <p className={styles.requester}>
              {currentQueueItem ? (
                <RequesterInline
                  displayName={currentQueueItem.requestedByDisplayName}
                  twitchId={currentQueueItem.requestedByTwitchId}
                  waitLabel={waitFor(currentQueueItem)}
                />
              ) : browserTrack ? (
                browserTrack.badgeLabel
              ) : (
                "REQ —"
              )}
            </p>
          </div>

          <div className={styles.transport}>
            <button
              type="button"
              className={styles.padButton}
              onClick={() => actions?.handlePlayPrevious()}
              disabled={trackControlsDisabled}
              aria-label="Предыдущий трек"
              title="Предыдущий трек"
            >
              <SkipBack size={18} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={`${styles.padButton} ${styles.padPrimary}`}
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
              className={styles.padButton}
              onClick={() => actions?.handleStop()}
              disabled={trackControlsDisabled}
              aria-label="Остановить"
              title="Остановить"
            >
              <Square size={16} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={styles.padButton}
              onClick={() => actions?.handleSkip()}
              disabled={trackControlsDisabled}
              aria-label="Следующий трек"
              title="Следующий трек"
            >
              <SkipForward size={18} aria-hidden="true" />
            </button>
          </div>

          <div className={styles.waveform} aria-hidden="true">
            {waveform.map((height, index) => (
              <span
                key={index}
                className={`${styles.waveBar} ${
                  (index + 1) / waveform.length <= progressRatio
                    ? styles.waveBarPlayed
                    : ""
                }`}
                style={{ height: `${Math.round(height * 100)}%` }}
              />
            ))}
          </div>
          <div className={styles.waveTime}>
            <span>{elapsedLabel}</span>
            <span>{durationLabel}</span>
          </div>
        </section>

        <section
          className={`${styles.deck} ${styles.deckB}`}
          aria-label="Дек B"
        >
          <header className={styles.deckHeader}>
            <span className={styles.deckTag}>DECK B · NEXT</span>
            <span className={styles.deckState}>
              {nextTrack ? `CUE ${queueSnapshot.queuedCount}` : "EMPTY"}
            </span>
          </header>

          <div className={styles.queueCard}>
            <span className={styles.queueCover}>
              {nextTrack?.track?.artworkUrl ? (
                <img src={nextTrack.track.artworkUrl} alt="" />
              ) : (
                <Music size={26} aria-hidden="true" />
              )}
            </span>

            <h2 className={styles.queueTitle}>
              {nextTrack?.track?.trackName ?? "Очередь пуста"}
            </h2>
            <p className={styles.queueAuthors}>
              {nextTrack?.track
                ? getAuthorsString(nextTrack.track.authors)
                : "Следующий заказ появится здесь"}
            </p>
            <TrackPlatformBadge
              track={nextTrack?.track}
              className={styles.platformBadge}
            />

            <dl className={styles.queueStats}>
              <div>
                <dt>Длина</dt>
                <dd>{formatDuration(nextTrack?.track?.duration ?? "PT0S")}</dd>
              </div>
              <div>
                <dt>Заказ</dt>
                <dd>
                  {nextTrack ? (
                    <RequesterInline
                      displayName={nextTrack.requestedByDisplayName}
                      twitchId={nextTrack.requestedByTwitchId}
                      waitLabel={waitFor(nextTrack)}
                    />
                  ) : (
                    "—"
                  )}
                </dd>
              </div>
              <div>
                <dt>Позиция</dt>
                <dd>{nextTrack ? "1 / " + queueSnapshot.queuedCount : "—"}</dd>
              </div>
            </dl>

            <div className={styles.cueActions}>
              <button
                type="button"
                className={styles.cueButton}
                onClick={() => nextTrack && handlePlayNow(nextTrack.id)}
                disabled={!nextTrack || playingNowId === nextTrack.id}
              >
                <Play size={15} aria-hidden="true" />
                Играть сейчас
              </button>
              <button
                type="button"
                className={styles.cueButton}
                onClick={() => actions?.handleSkip()}
                disabled={trackControlsDisabled || !nextTrack}
              >
                <SkipForward size={15} aria-hidden="true" />
                Skip
              </button>
            </div>
          </div>
        </section>

        <section className={styles.mixer} aria-label="Микшер">
          <div className={styles.mixerChannel}>
            <span className={styles.mixerLabel}>CH 01</span>
            <span className={styles.mixerValue}>{Math.round(volume)}</span>
            <label className={styles.fader}>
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
          </div>

          <div className={styles.mixerChannel}>
            <span className={styles.mixerLabel}>MASTER</span>
            <div className={styles.vu} aria-hidden="true">
              {Array.from({ length: 12 }, (_, index) => (
                <span
                  key={index}
                  className={
                    index / 12 < volume / 100 && !isMuted
                      ? index > 9
                        ? styles.vuRed
                        : index > 7
                          ? styles.vuAmber
                          : styles.vuGreen
                      : undefined
                  }
                />
              ))}
            </div>
            <button
              type="button"
              className={`${styles.muteButton} ${isMuted ? styles.muteButtonActive : ""}`}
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
              {isMuted ? "MUTED" : "SOUND"}
            </button>
          </div>

          <div className={styles.mixerChannel}>
            <span className={styles.mixerLabel}>OUTPUT</span>
            <button
              type="button"
              className={styles.modeButton}
              onClick={() => actions?.handleToggleVideoState()}
              disabled={trackControlsDisabled}
              aria-label={`Режим показа: ${videoStateLabel}. Переключить`}
            >
              {videoState === PlayerStateVideoStateEnum.NoVideo ? (
                <VideoOff size={16} aria-hidden="true" />
              ) : (
                <Video size={16} aria-hidden="true" />
              )}
              {videoStateLabel}
            </button>
            <span className={styles.mixerHint}>
              {isPlaying ? "LIVE" : isPaused ? "HOLD" : "IDLE"}
            </span>
          </div>
        </section>
      </div>

      <DeckCueList
        items={queueSnapshot.upNext}
        deletingId={deletingId}
        playingNowId={playingNowId}
        onDelete={handleDeleteFromQueue}
        onPlayNow={handlePlayNow}
        onMoveUp={handleMoveUp}
        onMoveDown={handleMoveDown}
      />

      <AddTrackModal />
    </div>
  );
}
