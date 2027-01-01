import {
  History,
  ListMusic,
  Music,
  Pause,
  Play,
  Plus,
  SkipBack,
  SkipForward,
  Square,
  Users,
  Video,
  VideoOff,
  Volume2,
  VolumeX,
} from "lucide-react";
import { useCallback, useMemo, useState } from "react";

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
import { getAuthorsString } from "../../utils";
import { RailQueueRow } from "./RailQueueRow";
import styles from "./SoundRequestPlayerRail.module.scss";

type RailSection = "queue" | "history" | "viewers";

const SECTIONS: {
  id: RailSection;
  label: string;
  icon: typeof ListMusic;
}[] = [
  { id: "queue", label: "Очередь", icon: ListMusic },
  { id: "history", label: "История", icon: History },
  { id: "viewers", label: "Зрители", icon: Users },
];

const SECTION_TITLES: Record<RailSection, string> = {
  queue: "Очередь запросов",
  history: "История эфира",
  viewers: "Кто заказывает",
};

const YOUTUBE_ICON = assetUrl("icons/providers/youtube.svg");

/**
 * Раскладка «Music-Service Rail».
 *
 * Левая колонка — постоянная навигация по разделам пульта, центр — крупная
 * карточка текущего трека и список, справа — что играет дальше. Как в
 * музыкальных сервисах: обложка и название важнее служебных кнопок.
 */
export function SoundRequestPlayerRail() {
  const [section, setSection] = useState<RailSection>("queue");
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
    elapsedSeconds,
    durationSeconds,
    progressRatio,
    isBrowserTrack,
    browserTrack,
    trackControlsDisabled,
  } = transport;

  const controlsDisabled = loading || !actions;
  const progressAriaText =
    browserTrack && !browserTrack.hasDuration
      ? elapsedLabel
      : `${elapsedLabel} из ${durationLabel}`;

  const handleTogglePlayPause = useCallback(() => {
    actions?.handleTogglePlayPause();
  }, [actions]);

  const handleVolumeChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      actions?.handleVolumeChange(Number(event.target.value));
    },
    [actions]
  );

  const transportStateLabel = isPlaying
    ? "Играет"
    : isPaused
      ? "Пауза"
      : "Остановлено";

  const videoStateView = useMemo(() => {
    switch (videoState) {
      case PlayerStateVideoStateEnum.NoVideo: {
        return { icon: VideoOff, label: "Без видео" };
      }
      case PlayerStateVideoStateEnum.AudioOnly: {
        return { icon: Music, label: "Только аудио" };
      }
      default: {
        return { icon: Video, label: "Видео" };
      }
    }
  }, [videoState]);

  const VideoStateIcon = videoStateView.icon;

  const nextUp = queueSnapshot.upNext.slice(0, 3);
  const activeList =
    section === "queue"
      ? queueSnapshot.upNext
      : section === "history"
        ? queueSnapshot.history
        : [];

  const renderListBody = () => {
    if (section === "viewers") {
      if (queueSnapshot.requesters.length === 0) {
        return (
          <p className={styles.emptyNote}>
            Пока никто не заказывал — список появится с первым запросом.
          </p>
        );
      }

      return (
        <ul className={styles.viewerList}>
          {queueSnapshot.requesters.map((requester, index) => (
            <li key={requester.twitchId} className={styles.viewerRow}>
              <span className={styles.viewerPlace}>{index + 1}</span>
              <span className={styles.viewerName}>
                {
                  <RequesterInline
                    displayName={requester.displayName}
                    twitchId={requester.twitchId}
                  />
                }
              </span>
              <span className={styles.viewerCount}>
                {requester.requestCount}{" "}
                {requester.requestCount === 1 ? "трек" : "трека"}
              </span>
            </li>
          ))}
        </ul>
      );
    }

    if (activeList.length === 0) {
      if (section === "queue") {
        return (
          <div className={styles.emptyState}>
            <span className={styles.emptyIcon} aria-hidden="true">
              <ListMusic size={28} />
            </span>
            <p className={styles.emptyTitle}>Очередь пуста</p>
            <p className={styles.emptyText}>
              Добавьте трек кнопкой в рейле или дайте зрителям ссылку на заказ —
              заказы появятся здесь.
            </p>
            <button
              type="button"
              className={styles.emptyButton}
              onClick={openAddTrackModal}
            >
              <Plus size={16} aria-hidden="true" />
              Добавить трек
            </button>
          </div>
        );
      }

      return (
        <p className={styles.emptyNote}>
          История пуста — здесь появятся последние сыгранные треки.
        </p>
      );
    }

    return (
      <table className={styles.table}>
        <caption className={styles.srOnly}>{SECTION_TITLES[section]}</caption>
        <thead>
          <tr>
            <th scope="col" className={styles.colIndex}>
              №
            </th>
            <th scope="col">Трек</th>
            <th scope="col" className={styles.colRequester}>
              Заказчик
            </th>
            <th scope="col" className={styles.colDuration}>
              Время
            </th>
            <th scope="col" className={styles.colActions}>
              <span className={styles.srOnly}>Действия</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {activeList.map((item, index) => (
            <RailQueueRow
              key={item.id}
              item={item}
              position={index + 1}
              isHistory={section === "history"}
              isDeleting={deletingId === item.id}
              isPlayNowPending={playingNowId === item.id}
              onDelete={handleDeleteFromQueue}
              onPlayNow={handlePlayNow}
              onMoveUp={handleMoveUp}
              onMoveDown={handleMoveDown}
            />
          ))}
        </tbody>
      </table>
    );
  };

  return (
    <div className={styles.root} data-testid="sr-layout-rail">
      <nav className={styles.rail} aria-label="Разделы пульта">
        <span className={styles.brand} aria-hidden="true">
          SR
        </span>

        <ul className={styles.railNav}>
          {SECTIONS.map(item => {
            const Icon = item.icon;
            const isActive = section === item.id;

            return (
              <li key={item.id}>
                <button
                  type="button"
                  className={`${styles.railButton} ${isActive ? styles.railButtonActive : ""}`}
                  onClick={() => setSection(item.id)}
                  aria-pressed={isActive}
                  title={item.label}
                >
                  <Icon size={20} aria-hidden="true" />
                  <span className={styles.railLabel}>{item.label}</span>
                </button>
              </li>
            );
          })}
        </ul>

        <div className={styles.railFooter}>
          <button
            type="button"
            className={styles.railButton}
            onClick={openAddTrackModal}
            title="Добавить трек в очередь"
          >
            <Plus size={20} aria-hidden="true" />
            <span className={styles.railLabel}>Трек</span>
          </button>
          <button
            type="button"
            className={styles.railButton}
            onClick={openAddTrackModal}
            title="Заказать трек с YouTube"
            data-testid="button-youtube-add-track"
          >
            <img
              src={YOUTUBE_ICON}
              alt=""
              className={styles.railProviderIcon}
              aria-hidden="true"
            />
            <span className={styles.railLabel}>YouTube</span>
          </button>
        </div>
      </nav>

      <main className={styles.main}>
        <section
          className={`${styles.hero} ${isPlaying ? styles.heroPlaying : ""}`}
        >
          <div className={styles.cover}>
            {currentTrack?.artworkUrl ? (
              <img src={currentTrack.artworkUrl} alt="" />
            ) : (
              <div className={styles.coverFallback} aria-hidden="true">
                <Music size={42} />
              </div>
            )}
            {isPlaying && (
              <span className={styles.equalizer} aria-hidden="true">
                <span />
                <span />
                <span />
                <span />
              </span>
            )}
          </div>

          <div className={styles.heroBody}>
            <p className={styles.eyebrow}>
              <span
                className={`${styles.stateDot} ${isPlaying ? styles.stateDotLive : ""}`}
                aria-hidden="true"
              />
              {transportStateLabel}
              {currentQueueItem?.requestedByDisplayName?.trim() ||
              currentQueueItem?.requestedByTwitchId?.trim() ? (
                <>
                  <span className={styles.eyebrowDivider} aria-hidden="true" />
                  заказал{" "}
                  {
                    <RequesterInline
                      displayName={currentQueueItem.requestedByDisplayName}
                      twitchId={currentQueueItem.requestedByTwitchId}
                      waitLabel={waitFor(currentQueueItem)}
                    />
                  }
                </>
              ) : browserTrack ? (
                <>
                  <span className={styles.eyebrowDivider} aria-hidden="true" />
                  {browserTrack.badgeLabel}
                </>
              ) : null}
            </p>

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

            <div className={styles.progress}>
              <span className={styles.progressTime}>{elapsedLabel}</span>
              <div
                className={styles.progressTrack}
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
                <div
                  className={styles.progressFill}
                  style={{ width: `${Math.round(progressRatio * 100)}%` }}
                />
              </div>
              <span className={styles.progressTime}>{durationLabel}</span>
            </div>

            <div className={styles.controls}>
              <div className={styles.transport}>
                <button
                  type="button"
                  className={styles.ghostButton}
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
                  onClick={handleTogglePlayPause}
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
                  className={styles.ghostButton}
                  onClick={() => actions?.handleStop()}
                  disabled={trackControlsDisabled}
                  aria-label="Остановить"
                  title="Остановить"
                >
                  <Square size={16} aria-hidden="true" />
                </button>
                <button
                  type="button"
                  className={styles.ghostButton}
                  onClick={() => actions?.handleSkip()}
                  disabled={trackControlsDisabled}
                  aria-label="Следующий трек"
                  title="Следующий трек"
                >
                  <SkipForward size={18} aria-hidden="true" />
                </button>
              </div>

              <div className={styles.volume}>
                <button
                  type="button"
                  className={styles.ghostButton}
                  onClick={() => actions?.handleMute()}
                  disabled={controlsDisabled}
                  aria-label={isMuted ? "Включить звук" : "Выключить звук"}
                  aria-pressed={isMuted}
                  title={isMuted ? "Включить звук" : "Выключить звук"}
                >
                  {isMuted ? (
                    <VolumeX size={18} aria-hidden="true" />
                  ) : (
                    <Volume2 size={18} aria-hidden="true" />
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
                <span className={styles.volumeValue}>
                  {Math.round(volume)}%
                </span>
              </div>

              <button
                type="button"
                className={`${styles.ghostButton} ${styles.videoButton}`}
                onClick={() => actions?.handleToggleVideoState()}
                disabled={trackControlsDisabled}
                aria-label={`Режим показа: ${videoStateView.label}. Переключить`}
                title={`Режим показа: ${videoStateView.label}`}
              >
                <VideoStateIcon size={18} aria-hidden="true" />
                <span className={styles.videoLabel}>
                  {videoStateView.label}
                </span>
              </button>
            </div>
          </div>
        </section>

        <section className={styles.listPanel} aria-live="polite">
          <header className={styles.listHeader}>
            <h2 className={styles.listTitle}>{SECTION_TITLES[section]}</h2>
            <p className={styles.listMeta}>
              {section === "queue"
                ? `${queueSnapshot.queuedCount} в очереди · ${queueSnapshot.totalDurationLabel}`
                : section === "history"
                  ? `${queueSnapshot.history.length} последних треков`
                  : `${queueSnapshot.requesters.length} зрителей`}
            </p>
          </header>

          <div className={styles.listScroll}>{renderListBody()}</div>
        </section>
      </main>

      <aside className={styles.side} aria-label="Что играет дальше">
        <h2 className={styles.sideTitle}>Далее</h2>

        {nextUp.length === 0 ? (
          <p className={styles.emptyNote}>Следующих треков нет.</p>
        ) : (
          <ol className={styles.nextList}>
            {nextUp.map((item, index) => (
              <li key={item.id} className={styles.nextItem}>
                <span className={styles.nextPlace}>{index + 1}</span>
                <span className={styles.nextCover}>
                  {item.track?.artworkUrl ? (
                    <img src={item.track.artworkUrl} alt="" />
                  ) : (
                    <Music size={16} aria-hidden="true" />
                  )}
                </span>
                <span className={styles.nextBody}>
                  <span className={styles.nextName}>
                    {item.track?.trackName}
                  </span>
                  <span className={styles.nextMetaLine}>
                    <span className={styles.nextAuthor}>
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

        <dl className={styles.stats}>
          <div className={styles.statRow}>
            <dt>В очереди</dt>
            <dd>{queueSnapshot.queuedCount}</dd>
          </div>
          <div className={styles.statRow}>
            <dt>Общее время</dt>
            <dd>{queueSnapshot.totalDurationLabel}</dd>
          </div>
          <div className={styles.statRow}>
            <dt>Провайдер</dt>
            <dd>YouTube</dd>
          </div>
        </dl>

        <div className={styles.sideActions}>
          <button
            type="button"
            className={styles.sideButton}
            onClick={() => actions?.handleSkip()}
            disabled={trackControlsDisabled || queueSnapshot.queuedCount === 0}
          >
            <SkipForward size={16} aria-hidden="true" />
            Следующий
          </button>
          <button
            type="button"
            className={styles.sideButton}
            onClick={() => setSection("queue")}
          >
            <ListMusic size={16} aria-hidden="true" />К очереди
          </button>
        </div>

        <button
          type="button"
          className={styles.addButton}
          onClick={openAddTrackModal}
        >
          <Plus size={18} aria-hidden="true" />
          Добавить трек
        </button>
      </aside>

      <AddTrackModal />
    </div>
  );
}
