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
import { useCallback } from "react";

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
import styles from "./SoundRequestPlayerFanzine.module.scss";

const YOUTUBE_ICON = assetUrl("icons/providers/youtube.svg");

/**
 * Раскладка «Brutalist Fanzine».
 *
 * Пульт собран как номер самиздата: газетная шапка, крупный заголовок,
 * толстые рамки, нулевые радиусы, жёсткая тень-отступ и никаких плавных
 * переходов. Единственный светлый вариант серии: на фоне остальных тёмных
 * пультов он читается как другой инструмент, а не как другая палитра.
 */
export function SoundRequestPlayerFanzine() {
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

  const handleVolumeChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      actions?.handleVolumeChange(Number(event.target.value));
    },
    [actions]
  );

  const stamp = isPlaying ? "ИГРАЕТ" : isPaused ? "ПАУЗА" : "СТОП";
  const issueDate = new Date().toLocaleDateString("ru-RU", {
    day: "2-digit",
    month: "long",
    year: "numeric",
  });

  return (
    <div className={styles.root} data-testid="sr-layout-fanzine">
      <header className={styles.masthead}>
        <div className={styles.mastTitle}>
          <span className={styles.mastBrand}>SOUND REQUEST</span>
          <span className={styles.mastSub}>трибуна пульта · выпуск № 001</span>
        </div>

        <div className={styles.mastMeta}>
          <span>{issueDate}</span>
          <span>в очереди: {queueSnapshot.queuedCount}</span>
          <span>звучание: {queueSnapshot.totalDurationLabel}</span>
        </div>

        <span
          className={`${styles.stamp} ${isPlaying ? styles.stampLive : ""}`}
          aria-label={`Состояние пульта: ${stamp}`}
        >
          {stamp}
        </span>
      </header>

      <div className={styles.body}>
        <section className={styles.lead} aria-labelledby="fanzine-lead">
          <p className={styles.kicker}>Главное на эфире</p>

          <h1 className={styles.headline} id="fanzine-lead">
            {currentTrack?.trackName ?? "Очередь пуста"}
          </h1>

          <p className={styles.byline}>
            {browserTrack
              ? browserTrack.subtitle
              : currentTrack
                ? getAuthorsString(currentTrack.authors)
                : "добавьте первый трек"}
            {currentQueueItem?.requestedByDisplayName?.trim() ||
            currentQueueItem?.requestedByTwitchId?.trim() ? (
              <span className={styles.bylineReq}>
                {" "}
                / заказ:{" "}
                {
                  <RequesterInline
                    displayName={currentQueueItem.requestedByDisplayName}
                    twitchId={currentQueueItem.requestedByTwitchId}
                    waitLabel={waitFor(currentQueueItem)}
                  />
                }
              </span>
            ) : browserTrack ? (
              <span className={styles.bylineReq}>
                {" "}
                / {browserTrack.badgeLabel}
              </span>
            ) : null}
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

          <figure className={styles.figure}>
            <div className={styles.figureFrame}>
              {currentTrack?.artworkUrl ? (
                <img src={currentTrack.artworkUrl} alt="" />
              ) : (
                <span className={styles.figureEmpty} aria-hidden="true">
                  <Music size={44} />
                </span>
              )}
            </div>
            <figcaption className={styles.figureCaption}>
              {elapsedLabel} / {durationLabel}
            </figcaption>
          </figure>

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

          <blockquote className={styles.pullQuote}>
            {queueSnapshot.upNext.length === 0 ? (
              "Очередь пуста. Самое время позвать зрителей заказывать."
            ) : (
              <>
                <span>
                  {`Далее: ${queueSnapshot.upNext[0].track?.trackName ?? "—"} — ${getAuthorsString(
                    queueSnapshot.upNext[0].track?.authors
                  )}. Держим ещё ${queueSnapshot.queuedCount} в запасе.`}
                </span>
                <TrackPlatformBadge
                  track={queueSnapshot.upNext[0].track}
                  className={`${styles.platformBadge} ${styles.pullQuoteBadge}`}
                />
              </>
            )}
          </blockquote>

          <div className={styles.transport}>
            <button
              type="button"
              className={styles.chunk}
              onClick={() => actions?.handlePlayPrevious()}
              disabled={trackControlsDisabled}
              aria-label="Предыдущий трек"
              title="Предыдущий трек"
            >
              <SkipBack size={18} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={`${styles.chunk} ${styles.chunkInvert}`}
              onClick={() => actions?.handleTogglePlayPause()}
              disabled={trackControlsDisabled}
              aria-label={isPlaying ? "Пауза" : "Воспроизвести"}
              title={isPlaying ? "Пауза" : "Воспроизвести"}
            >
              {isPlaying ? (
                <Pause size={20} aria-hidden="true" />
              ) : (
                <Play size={20} aria-hidden="true" />
              )}
            </button>
            <button
              type="button"
              className={styles.chunk}
              onClick={() => actions?.handleStop()}
              disabled={trackControlsDisabled}
              aria-label="Остановить"
              title="Остановить"
            >
              <Square size={16} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={styles.chunk}
              onClick={() => actions?.handleSkip()}
              disabled={trackControlsDisabled}
              aria-label="Следующий трек"
              title="Следующий трек"
            >
              <SkipForward size={18} aria-hidden="true" />
            </button>
          </div>
        </section>

        <section className={styles.aside} aria-labelledby="fanzine-queue">
          <h2 className={styles.asideTitle} id="fanzine-queue">
            Очередь
          </h2>

          {queueSnapshot.upNext.length === 0 ? (
            <p className={styles.asideEmpty}>
              Пусто. Заказы зрителей появятся здесь списком.
            </p>
          ) : (
            <ol className={styles.queueList}>
              {queueSnapshot.upNext.map((item, index) => {
                const track = item.track;

                return (
                  <li
                    key={item.id}
                    className={styles.queueRow}
                    data-testid={`fanzine-row-${item.id}`}
                  >
                    <span className={styles.queueNumber}>
                      {String(index + 1).padStart(2, "0")}
                    </span>

                    <span className={styles.queueMain}>
                      <span className={styles.queueLine}>
                        <span className={styles.queueName}>
                          {track?.trackName}
                        </span>
                        <span className={styles.queueDots} aria-hidden="true" />
                        <span className={styles.queueDuration}>
                          {formatDuration(track?.duration ?? "PT0S")}
                        </span>
                      </span>
                      <span className={styles.queueMetaLine}>
                        <span className={styles.queueMeta}>
                          {getAuthorsString(track?.authors)} ·{" "}
                          <RequesterInline
                            displayName={item.requestedByDisplayName}
                            twitchId={item.requestedByTwitchId}
                            waitLabel={waitFor(item)}
                            avatarSize="1.15em"
                          />
                        </span>
                        <TrackPlatformBadge
                          track={track}
                          className={styles.platformBadge}
                        />
                      </span>
                    </span>

                    <span className={styles.queueActions}>
                      <button
                        type="button"
                        className={styles.smallChunk}
                        onClick={() => handleMoveUp(item.id)}
                        aria-label={`Поднять «${track?.trackName}» в очереди`}
                        title="Выше"
                      >
                        ↑
                      </button>
                      <button
                        type="button"
                        className={styles.smallChunk}
                        onClick={() => handleMoveDown(item.id)}
                        aria-label={`Опустить «${track?.trackName}» в очереди`}
                        title="Ниже"
                      >
                        ↓
                      </button>
                      <button
                        type="button"
                        className={styles.smallChunk}
                        onClick={() => handlePlayNow(item.id)}
                        disabled={playingNowId === item.id}
                        aria-label={`Запустить «${track?.trackName}» сейчас`}
                        title="Играть сейчас"
                      >
                        ▶
                      </button>
                      <button
                        type="button"
                        className={`${styles.smallChunk} ${styles.smallChunkDanger}`}
                        onClick={() => handleDeleteFromQueue(item.id)}
                        disabled={deletingId === item.id}
                        aria-label={`Убрать «${track?.trackName}» из очереди`}
                        title="Убрать из очереди"
                      >
                        ✕
                      </button>
                    </span>
                  </li>
                );
              })}
            </ol>
          )}

          <div className={styles.historyBlock}>
            <h2 className={styles.asideTitle}>Было</h2>
            {queueSnapshot.history.length === 0 ? (
              <p className={styles.asideEmpty}>Пока ничего не играло.</p>
            ) : (
              <ul className={styles.historyList}>
                {queueSnapshot.history.map(item => (
                  <li key={item.id} className={styles.historyRow}>
                    <span className={styles.historyName}>
                      {item.track?.trackName}
                    </span>
                    <TrackPlatformBadge
                      track={item.track}
                      className={styles.platformBadge}
                    />
                    <button
                      type="button"
                      className={styles.smallChunk}
                      onClick={() => handlePlayNow(item.id)}
                      disabled={playingNowId === item.id}
                      aria-label={`Запустить «${item.track?.trackName}» сейчас`}
                      title="Играть сейчас"
                    >
                      ▶
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </section>
      </div>

      <footer className={styles.strip}>
        <div className={styles.stripBlock}>
          <span className={styles.stripLabel}>Громкость</span>
          <div className={styles.volumeRow}>
            <button
              type="button"
              className={styles.smallChunk}
              onClick={() => actions?.handleMute()}
              disabled={controlsDisabled}
              aria-label={isMuted ? "Включить звук" : "Выключить звук"}
              aria-pressed={isMuted}
            >
              {isMuted ? (
                <VolumeX size={14} aria-hidden="true" />
              ) : (
                <Volume2 size={14} aria-hidden="true" />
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
            <span className={styles.volumeValue}>{Math.round(volume)}%</span>
          </div>
        </div>

        <div className={styles.stripBlock}>
          <span className={styles.stripLabel}>Показ</span>
          <div className={styles.volumeRow}>
            <button
              type="button"
              className={styles.smallChunk}
              onClick={() => actions?.handleToggleVideoState()}
              disabled={trackControlsDisabled}
              aria-label={`Режим показа: ${videoState}. Переключить`}
              title="Переключить режим показа"
            >
              {videoState === PlayerStateVideoStateEnum.NoVideo ? (
                <VideoOff size={14} aria-hidden="true" />
              ) : (
                <Video size={14} aria-hidden="true" />
              )}
            </button>
            <span className={styles.stripValue}>
              {videoState === PlayerStateVideoStateEnum.NoVideo
                ? "без видео"
                : videoState === PlayerStateVideoStateEnum.AudioOnly
                  ? "аудио"
                  : "видео"}
            </span>
          </div>
        </div>

        <div className={styles.stripBlock}>
          <span className={styles.stripLabel}>Источник</span>
          <button
            type="button"
            className={`${styles.smallChunk} ${styles.providerChunk}`}
            onClick={openAddTrackModal}
            title="Заказать трек с YouTube"
            data-testid="button-youtube-add-track"
          >
            <img src={YOUTUBE_ICON} alt="" aria-hidden="true" />
            YouTube
          </button>
        </div>

        <button
          type="button"
          className={`${styles.chunk} ${styles.addChunk}`}
          onClick={openAddTrackModal}
        >
          <Plus size={18} aria-hidden="true" />
          Добавить трек
        </button>
      </footer>

      <AddTrackModal />
    </div>
  );
}
