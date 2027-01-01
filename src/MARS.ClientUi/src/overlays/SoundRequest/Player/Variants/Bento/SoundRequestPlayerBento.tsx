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
import { BentoQueueRows } from "./BentoQueueRows";
import styles from "./SoundRequestPlayerBento.module.scss";

const YOUTUBE_ICON = assetUrl("icons/providers/youtube.svg");

/**
 * Раскладка «Bento Grid».
 *
 * Шесть плиток разной ширины на одном экране без прокрутки страницы: обложка,
 * «сейчас играет», управление, очередь, история и «далее». Каждая плитка
 * прокручивается внутри себя, поэтому объём очереди не раздвигает интерфейс.
 */
export function SoundRequestPlayerBento() {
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

  const handleVolumeChange = useCallback(
    (value: number) => {
      actions?.handleVolumeChange(value);
    },
    [actions]
  );

  const videoModes = useMemo(
    () =>
      [
        { value: PlayerStateVideoStateEnum.Video, label: "Видео", icon: Video },
        {
          value: PlayerStateVideoStateEnum.NoVideo,
          label: "Без видео",
          icon: VideoOff,
        },
        {
          value: PlayerStateVideoStateEnum.AudioOnly,
          label: "Аудио",
          icon: Music,
        },
      ] as const,
    []
  );

  const stateLabel = isPlaying ? "В эфире" : isPaused ? "Пауза" : "Стоп";
  const providerIcon = YOUTUBE_ICON;

  return (
    <div className={styles.root} data-testid="sr-layout-bento">
      <header className={styles.header}>
        <span className={styles.brandMark} aria-hidden="true">
          SR
        </span>
        <span className={styles.brandName}>Sound Request · плитки</span>
        <span
          className={`${styles.stateChip} ${isPlaying ? styles.stateChipLive : ""}`}
        >
          {stateLabel}
        </span>
        <span className={styles.headerMeta}>
          {queueSnapshot.queuedCount} в очереди ·{" "}
          {queueSnapshot.totalDurationLabel}
        </span>
        <button
          type="button"
          className={styles.headerButton}
          onClick={openAddTrackModal}
        >
          <Plus size={15} aria-hidden="true" />
          Добавить
        </button>
      </header>

      <div className={styles.grid}>
        <section
          className={`${styles.tile} ${styles.coverTile}`}
          aria-label="Обложка текущего трека"
        >
          <div className={styles.cover}>
            {currentTrack?.artworkUrl ? (
              <img src={currentTrack.artworkUrl} alt="" />
            ) : (
              <span className={styles.coverFallback} aria-hidden="true">
                <Music size={40} />
              </span>
            )}
          </div>
          <div className={styles.coverFooter}>
            <span className={styles.coverRequester}>
              {currentQueueItem ? (
                <RequesterInline
                  displayName={currentQueueItem.requestedByDisplayName}
                  twitchId={currentQueueItem.requestedByTwitchId}
                  waitLabel={waitFor(currentQueueItem)}
                />
              ) : browserTrack ? (
                browserTrack.badgeLabel
              ) : (
                "нет заказа"
              )}
            </span>
            <span className={styles.coverDuration}>{durationLabel}</span>
          </div>
        </section>

        <section
          className={`${styles.tile} ${styles.nowTile}`}
          aria-label="Сейчас играет"
        >
          <h2 className={styles.tileLabel}>Сейчас играет</h2>
          <h1 className={styles.title}>
            {currentTrack?.trackName ?? "Очередь пуста"}
          </h1>
          <p className={styles.authors}>
            {browserTrack
              ? browserTrack.subtitle
              : currentTrack
                ? getAuthorsString(currentTrack.authors)
                : "Добавьте первый трек, чтобы начать эфир"}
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

          <dl className={styles.nowMeta}>
            <div>
              <dt>Заказ</dt>
              <dd>
                {currentQueueItem ? (
                  <RequesterInline
                    displayName={currentQueueItem.requestedByDisplayName}
                    twitchId={currentQueueItem.requestedByTwitchId}
                    waitLabel={waitFor(currentQueueItem)}
                  />
                ) : browserTrack ? (
                  browserTrack.badgeLabel
                ) : (
                  "—"
                )}
              </dd>
            </div>
            <div>
              <dt>Далее</dt>
              <dd className={styles.nowNext}>
                <span className={styles.nowNextName}>
                  {queueSnapshot.upNext[0]?.track?.trackName ?? "очередь пуста"}
                </span>
                <TrackPlatformBadge
                  track={queueSnapshot.upNext[0]?.track}
                  className={styles.platformBadge}
                />
              </dd>
            </div>
            <div>
              <dt>Позиция</dt>
              <dd>
                {queueSnapshot.queuedCount > 0
                  ? `1 / ${queueSnapshot.queuedCount + 1}`
                  : "—"}
              </dd>
            </div>
          </dl>

          <div className={styles.timeline}>
            <span className={styles.time}>{elapsedLabel}</span>
            <div
              className={styles.timelineTrack}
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
                className={styles.timelineFill}
                style={{ width: `${Math.round(progressRatio * 100)}%` }}
              />
            </div>
            <span className={styles.time}>{durationLabel}</span>
          </div>

          <div className={styles.transport}>
            <button
              type="button"
              className={styles.transportButton}
              onClick={() => actions?.handlePlayPrevious()}
              disabled={trackControlsDisabled}
              aria-label="Предыдущий трек"
              title="Предыдущий трек"
            >
              <SkipBack size={18} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={styles.playButton}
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
              className={styles.transportButton}
              onClick={() => actions?.handleStop()}
              disabled={trackControlsDisabled}
              aria-label="Остановить"
              title="Остановить"
            >
              <Square size={16} aria-hidden="true" />
            </button>
            <button
              type="button"
              className={styles.transportButton}
              onClick={() => actions?.handleSkip()}
              disabled={trackControlsDisabled}
              aria-label="Следующий трек"
              title="Следующий трек"
            >
              <SkipForward size={18} aria-hidden="true" />
            </button>
          </div>
        </section>

        <section
          className={`${styles.tile} ${styles.controlsTile}`}
          aria-label="Управление"
        >
          <h2 className={styles.tileLabel}>Управление</h2>

          <div className={styles.volumeRow}>
            <button
              type="button"
              className={styles.iconButton}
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
                onChange={event =>
                  handleVolumeChange(Number(event.target.value))
                }
                disabled={controlsDisabled}
              />
            </label>
            <span className={styles.volumeValue}>{Math.round(volume)}%</span>
          </div>

          <div className={styles.segmented}>
            {videoModes.map(mode => {
              const Icon = mode.icon;

              return (
                <button
                  key={mode.value}
                  type="button"
                  className={`${styles.segment} ${
                    videoState === mode.value ? styles.segmentActive : ""
                  }`}
                  onClick={() => actions?.handleSetVideoState(mode.value)}
                  disabled={trackControlsDisabled}
                  aria-pressed={videoState === mode.value}
                  title={mode.label}
                >
                  <Icon size={15} aria-hidden="true" />
                  {mode.label}
                </button>
              );
            })}
          </div>

          <button
            type="button"
            className={styles.providerButton}
            onClick={openAddTrackModal}
            title="Заказать трек с YouTube"
            data-testid="button-youtube-add-track"
          >
            <img src={providerIcon} alt="" aria-hidden="true" />
            YouTube
          </button>

          <dl className={styles.controlStats}>
            <div>
              <dt>В очереди</dt>
              <dd>{queueSnapshot.queuedCount}</dd>
            </div>
            <div>
              <dt>Звучание</dt>
              <dd>{queueSnapshot.totalDurationLabel}</dd>
            </div>
            <div>
              <dt>Заказчиков</dt>
              <dd>{queueSnapshot.requesters.length}</dd>
            </div>
          </dl>
        </section>

        <section
          className={`${styles.tile} ${styles.queueTile}`}
          aria-label="Очередь"
        >
          <div className={styles.tileHeader}>
            <h2 className={styles.tileLabel}>Очередь</h2>
            <span className={styles.tileMeta}>
              {String(queueSnapshot.queuedCount).padStart(2, "0")}
            </span>
          </div>

          <BentoQueueRows
            items={queueSnapshot.upNext}
            deletingId={deletingId}
            playingNowId={playingNowId}
            onDelete={handleDeleteFromQueue}
            onPlayNow={handlePlayNow}
            onMoveUp={handleMoveUp}
            onMoveDown={handleMoveDown}
          />
        </section>

        <section
          className={`${styles.tile} ${styles.historyTile}`}
          aria-label="История"
        >
          <div className={styles.tileHeader}>
            <h2 className={styles.tileLabel}>История</h2>
            <span className={styles.tileMeta}>
              {String(queueSnapshot.history.length).padStart(2, "0")}
            </span>
          </div>

          {queueSnapshot.history.length === 0 ? (
            <p className={styles.tileEmpty}>Пока ничего не играло.</p>
          ) : (
            <ul className={styles.historyList}>
              {queueSnapshot.history.map(item => (
                <li key={item.id} className={styles.historyItem}>
                  <span className={styles.historyCover}>
                    {item.track?.artworkUrl ? (
                      <img src={item.track.artworkUrl} alt="" />
                    ) : (
                      <Music size={14} aria-hidden="true" />
                    )}
                  </span>
                  <span className={styles.historyBody}>
                    <span className={styles.historyName}>
                      {item.track?.trackName}
                    </span>
                    <span className={styles.historyMetaLine}>
                      <span className={styles.historyMeta}>
                        {formatDuration(item.track?.duration ?? "PT0S")} ·{" "}
                        {
                          <RequesterInline
                            displayName={item.requestedByDisplayName}
                            twitchId={item.requestedByTwitchId}
                            waitLabel={waitFor(item)}
                          />
                        }
                      </span>
                      <TrackPlatformBadge
                        track={item.track}
                        className={styles.platformBadge}
                      />
                    </span>
                  </span>
                  <button
                    type="button"
                    className={styles.iconButton}
                    onClick={() => handlePlayNow(item.id)}
                    disabled={playingNowId === item.id}
                    aria-label={`Запустить «${item.track?.trackName}» сейчас`}
                    title="Играть сейчас"
                  >
                    <Play size={14} aria-hidden="true" />
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>

        <section
          className={`${styles.tile} ${styles.nextTile}`}
          aria-label="Далее"
        >
          <div className={styles.tileHeader}>
            <h2 className={styles.tileLabel}>Далее</h2>
            <span className={styles.tileMeta}>NEXT</span>
          </div>

          {queueSnapshot.upNext.length === 0 ? (
            <p className={styles.tileEmpty}>
              Очередь пуста — заказы появятся здесь.
            </p>
          ) : (
            <ol className={styles.nextList}>
              {queueSnapshot.upNext.slice(0, 4).map((item, index) => (
                <li key={item.id} className={styles.nextItem}>
                  <span className={styles.nextPlace}>{index + 1}</span>
                  <span className={styles.nextCover}>
                    {item.track?.artworkUrl ? (
                      <img src={item.track.artworkUrl} alt="" />
                    ) : (
                      <Music size={14} aria-hidden="true" />
                    )}
                  </span>
                  <span className={styles.nextBody}>
                    <span className={styles.nextName}>
                      {item.track?.trackName}
                    </span>
                    <span className={styles.nextMetaLine}>
                      <span className={styles.nextMeta}>
                        {getAuthorsString(item.track?.authors)}
                      </span>
                      <TrackPlatformBadge
                        track={item.track}
                        className={styles.platformBadge}
                      />
                    </span>
                  </span>
                </li>
              ))}
            </ol>
          )}

          <div className={styles.nextFoot}>
            <button
              type="button"
              className={styles.iconButton}
              onClick={() => actions?.handleSkip()}
              disabled={
                trackControlsDisabled || queueSnapshot.queuedCount === 0
              }
              aria-label="Следующий трек"
              title="Следующий трек"
            >
              <SkipForward size={16} aria-hidden="true" />
            </button>
            <span className={styles.nextFootText}>
              {queueSnapshot.totalDurationLabel} звучания
            </span>
          </div>
        </section>
      </div>

      <AddTrackModal />
    </div>
  );
}
