import {
  History,
  ListMusic,
  Music,
  Pause,
  Play,
  Plus,
  Settings,
  SkipBack,
  SkipForward,
  Square,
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
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./SoundRequestPlayerTabbed.module.scss";
import { TabbedHistoryCard } from "./TabbedHistoryCard";
import { TabbedQueueTable } from "./TabbedQueueTable";

const YOUTUBE_ICON = assetUrl("icons/providers/youtube.svg");

type DashboardTab = "now" | "queue" | "history" | "settings";

export interface SoundRequestPlayerTabbedProperties {
  /** Вкладка, открытая при первом рендере. */
  initialTab?: DashboardTab;
}

const TABS: { id: DashboardTab; label: string; icon: typeof ListMusic }[] = [
  { id: "now", label: "Сейчас", icon: Music },
  { id: "queue", label: "Очередь", icon: ListMusic },
  { id: "history", label: "История", icon: History },
  { id: "settings", label: "Настройки", icon: Settings },
];

const formatRequestTime = (value: string): string => {
  const date = new Date(value);

  if (Number.isNaN(date.getTime())) {
    return "—";
  }

  return date.toLocaleTimeString("ru-RU", {
    hour: "2-digit",
    minute: "2-digit",
  });
};

/**
 * Раскладка «Tabbed Dashboard».
 *
 * Верхние вкладки делят пульт на экраны: текущий трек, очередь, история,
 * настройки. Нижний док с мини-плеером виден на любой вкладке — управление не
 * пропадает при переходе в очередь или настройки. Так устроены дашборды
 * сервисов заказа музыки для стримеров (StreamElements Media Request): плеер,
 * очередь и настройки — разные вкладки одной панели.
 */
export function SoundRequestPlayerTabbed({
  initialTab = "now",
}: SoundRequestPlayerTabbedProperties) {
  const [tab, setTab] = useState<DashboardTab>(initialTab);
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

  const videoModes = useMemo(
    () =>
      [
        {
          value: PlayerStateVideoStateEnum.Video,
          label: "Видео",
          icon: Video,
        },
        {
          value: PlayerStateVideoStateEnum.NoVideo,
          label: "Без видео",
          icon: VideoOff,
        },
        {
          value: PlayerStateVideoStateEnum.AudioOnly,
          label: "Только аудио",
          icon: Music,
        },
      ] as const,
    []
  );

  const stateLabel = isPlaying ? "В эфире" : isPaused ? "Пауза" : "Стоп";
  const nextUp = queueSnapshot.upNext;
  const statusTrack = currentTrack?.trackName ?? "Ничего не играет";

  return (
    <div className={styles.root} data-testid="sr-layout-tabbed">
      <header className={styles.header}>
        <div className={styles.brand}>
          <span className={styles.brandMark} aria-hidden="true">
            SR
          </span>
          <span className={styles.brandText}>
            <span className={styles.brandTitle}>Sound Request</span>
            <span className={styles.brandSubtitle}>Панель эфира</span>
          </span>
        </div>

        <nav className={styles.tabs} aria-label="Экраны пульта">
          {TABS.map(item => {
            const Icon = item.icon;
            const isActive = tab === item.id;
            const badge =
              item.id === "queue" && queueSnapshot.queuedCount > 0
                ? queueSnapshot.queuedCount
                : undefined;

            return (
              <button
                key={item.id}
                type="button"
                role="tab"
                aria-selected={isActive}
                aria-controls={`sr-tab-panel-${item.id}`}
                id={`sr-tab-${item.id}`}
                className={`${styles.tab} ${isActive ? styles.tabActive : ""}`}
                onClick={() => setTab(item.id)}
              >
                <Icon size={16} aria-hidden="true" />
                {item.label}
                {badge === undefined ? null : (
                  <span className={styles.tabBadge}>{badge}</span>
                )}
              </button>
            );
          })}
        </nav>

        <div className={styles.headerActions}>
          <button
            type="button"
            className={styles.providerChip}
            onClick={openAddTrackModal}
            title="Заказать трек с YouTube"
            data-testid="button-youtube-add-track"
          >
            <img src={YOUTUBE_ICON} alt="" aria-hidden="true" />
            YouTube
          </button>
          <button
            type="button"
            className={styles.primaryAction}
            onClick={openAddTrackModal}
          >
            <Plus size={16} aria-hidden="true" />
            Добавить трек
          </button>
        </div>
      </header>

      <main
        className={styles.panel}
        id={`sr-tab-panel-${tab}`}
        role="tabpanel"
        aria-labelledby={`sr-tab-${tab}`}
      >
        {tab === "now" && (
          <section className={styles.stage}>
            <div className={styles.artwork}>
              {currentTrack?.artworkUrl ? (
                <img src={currentTrack.artworkUrl} alt="" />
              ) : (
                <span className={styles.artworkFallback} aria-hidden="true">
                  <Music size={48} />
                </span>
              )}
              <span
                className={`${styles.stateChip} ${isPlaying ? styles.stateChipLive : ""}`}
              >
                {stateLabel}
              </span>
            </div>

            <div className={styles.stageInfo}>
              <p className={styles.kicker}>
                Сейчас в эфире
                {currentQueueItem?.requestedByDisplayName?.trim() ||
                currentQueueItem?.requestedByTwitchId?.trim() ? (
                  <>
                    {" "}
                    · заказал{" "}
                    {
                      <RequesterInline
                        displayName={currentQueueItem.requestedByDisplayName}
                        twitchId={currentQueueItem.requestedByTwitchId}
                        waitLabel={waitFor(currentQueueItem)}
                      />
                    }
                  </>
                ) : browserTrack ? (
                  <> · {browserTrack.badgeLabel}</>
                ) : null}
              </p>

              <h1 className={styles.title}>
                {currentTrack?.trackName ?? "Очередь пуста"}
              </h1>
              <p className={styles.subtitle}>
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
                  aria-valuemax={transport.durationSeconds}
                  aria-valuenow={transport.elapsedSeconds}
                  aria-valuetext={progressAriaText}
                >
                  <span
                    className={styles.timelineFill}
                    style={{ width: `${Math.round(progressRatio * 100)}%` }}
                  />
                </div>
                <span className={styles.time}>{durationLabel}</span>
              </div>

              <div className={styles.bigTransport}>
                <button
                  type="button"
                  className={styles.roundButton}
                  onClick={() => actions?.handlePlayPrevious()}
                  disabled={trackControlsDisabled}
                  aria-label="Предыдущий трек"
                  title="Предыдущий трек"
                >
                  <SkipBack size={20} aria-hidden="true" />
                </button>
                <button
                  type="button"
                  className={styles.playCircle}
                  onClick={() => actions?.handleTogglePlayPause()}
                  disabled={trackControlsDisabled}
                  aria-label={isPlaying ? "Пауза" : "Воспроизвести"}
                  title={isPlaying ? "Пауза" : "Воспроизвести"}
                >
                  {isPlaying ? (
                    <Pause size={26} aria-hidden="true" />
                  ) : (
                    <Play size={26} aria-hidden="true" />
                  )}
                </button>
                <button
                  type="button"
                  className={styles.roundButton}
                  onClick={() => actions?.handleStop()}
                  disabled={trackControlsDisabled}
                  aria-label="Остановить"
                  title="Остановить"
                >
                  <Square size={18} aria-hidden="true" />
                </button>
                <button
                  type="button"
                  className={styles.roundButton}
                  onClick={() => actions?.handleSkip()}
                  disabled={trackControlsDisabled}
                  aria-label="Следующий трек"
                  title="Следующий трек"
                >
                  <SkipForward size={20} aria-hidden="true" />
                </button>
              </div>

              <dl className={styles.metrics}>
                <div className={styles.metric}>
                  <dt>В очереди</dt>
                  <dd>{queueSnapshot.queuedCount}</dd>
                </div>
                <div className={styles.metric}>
                  <dt>Звучание</dt>
                  <dd>{queueSnapshot.totalDurationLabel}</dd>
                </div>
                <div className={styles.metric}>
                  <dt>Режим</dt>
                  <dd>
                    {videoModes.find(mode => mode.value === videoState)?.label}
                  </dd>
                </div>
              </dl>

              {queueSnapshot.history.length > 0 && (
                <div className={styles.recentStrip}>
                  <h2 className={styles.stripTitle}>Недавно играли</h2>
                  <ul className={styles.recentList}>
                    {queueSnapshot.history.slice(0, 4).map(item => (
                      <li key={item.id} className={styles.recentItem}>
                        <span className={styles.recentCover}>
                          {item.track?.artworkUrl ? (
                            <img src={item.track.artworkUrl} alt="" />
                          ) : (
                            <Music size={14} aria-hidden="true" />
                          )}
                        </span>
                        <span className={styles.recentBody}>
                          <span className={styles.recentName}>
                            {item.track?.trackName}
                          </span>
                          <span className={styles.recentMetaLine}>
                            <span className={styles.recentMeta}>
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
                  </ul>
                </div>
              )}

              <div className={styles.nextStrip}>
                <h2 className={styles.stripTitle}>Далее</h2>
                {nextUp.length === 0 ? (
                  <p className={styles.stripEmpty}>Очередь пуста</p>
                ) : (
                  <ul className={styles.stripList}>
                    {nextUp.map((item, index) => (
                      <li key={item.id} className={styles.stripItem}>
                        <span className={styles.stripPlace}>{index + 1}</span>
                        <span className={styles.stripCover}>
                          {item.track?.artworkUrl ? (
                            <img src={item.track.artworkUrl} alt="" />
                          ) : (
                            <Music size={14} aria-hidden="true" />
                          )}
                        </span>
                        <span className={styles.stripBody}>
                          <span className={styles.stripName}>
                            {item.track?.trackName}
                          </span>
                          <span className={styles.stripMetaLine}>
                            <span className={styles.stripMeta}>
                              {
                                <RequesterInline
                                  displayName={item.requestedByDisplayName}
                                  twitchId={item.requestedByTwitchId}
                                  waitLabel={waitFor(item)}
                                />
                              }{" "}
                              · {formatDuration(item.track?.duration ?? "PT0S")}
                            </span>
                            <TrackPlatformBadge
                              track={item.track}
                              className={styles.platformBadge}
                            />
                          </span>
                        </span>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </div>

            <aside className={styles.stageAside}>
              <div className={styles.requesters}>
                <h2 className={styles.stripTitle}>Топ заказчиков</h2>
                <ul className={styles.requesterList}>
                  {queueSnapshot.requesters.slice(0, 6).map(requester => (
                    <li
                      key={requester.twitchId}
                      className={styles.requesterRow}
                    >
                      <span
                        className={styles.requesterAvatar}
                        aria-hidden="true"
                      >
                        {requester.twitchId.slice(0, 1).toUpperCase()}
                      </span>
                      <span className={styles.requesterName}>
                        {
                          <RequesterInline
                            displayName={requester.displayName}
                            twitchId={requester.twitchId}
                          />
                        }
                      </span>
                      <span className={styles.requesterCount}>
                        {requester.requestCount}
                      </span>
                    </li>
                  ))}
                </ul>
              </div>

              <div className={styles.quickCard}>
                <h2 className={styles.stripTitle}>Быстрые действия</h2>
                <button
                  type="button"
                  className={styles.quickButton}
                  onClick={openAddTrackModal}
                >
                  <Plus size={15} aria-hidden="true" />
                  Добавить трек
                </button>
                <button
                  type="button"
                  className={styles.quickButton}
                  onClick={openAddTrackModal}
                  data-testid="button-youtube-add-track"
                >
                  <img src={YOUTUBE_ICON} alt="" aria-hidden="true" />
                  Заказать с YouTube
                </button>
                <button
                  type="button"
                  className={styles.quickButton}
                  onClick={() => setTab("settings")}
                >
                  <Settings size={15} aria-hidden="true" />
                  Настройки пульта
                </button>
              </div>
            </aside>
          </section>
        )}

        {tab === "queue" && (
          <section className={styles.section}>
            <header className={styles.sectionHeader}>
              <h2 className={styles.sectionTitle}>Очередь запросов</h2>
              <p className={styles.sectionMeta}>
                {queueSnapshot.queuedCount} треков ·{" "}
                {queueSnapshot.totalDurationLabel} звучания
              </p>
            </header>

            <TabbedQueueTable
              items={nextUp}
              formatRequestTime={formatRequestTime}
              deletingId={deletingId}
              playingNowId={playingNowId}
              onDelete={handleDeleteFromQueue}
              onPlayNow={handlePlayNow}
              onMoveUp={handleMoveUp}
              onMoveDown={handleMoveDown}
            />
          </section>
        )}

        {tab === "history" && (
          <section className={styles.section}>
            <header className={styles.sectionHeader}>
              <h2 className={styles.sectionTitle}>История эфира</h2>
              <p className={styles.sectionMeta}>
                {queueSnapshot.history.length} последних треков
              </p>
            </header>

            {queueSnapshot.history.length === 0 ? (
              <p className={styles.emptyNote}>
                История пуста — здесь появятся последние сыгранные треки.
              </p>
            ) : (
              <ul className={styles.historyGrid}>
                {queueSnapshot.history.map(item => (
                  <TabbedHistoryCard
                    key={item.id}
                    item={item}
                    onPlayNow={handlePlayNow}
                    isPlayNowPending={playingNowId === item.id}
                  />
                ))}
              </ul>
            )}
          </section>
        )}

        {tab === "settings" && (
          <section className={styles.section}>
            <header className={styles.sectionHeader}>
              <h2 className={styles.sectionTitle}>Настройки пульта</h2>
              <p className={styles.sectionMeta}>Режим показа и громкость</p>
            </header>

            <div className={styles.settingsGrid}>
              <article className={styles.settingCard}>
                <h3 className={styles.settingTitle}>Источник треков</h3>
                <p className={styles.settingHint}>
                  SoundRequest заказывает треки с YouTube; переключателя
                  провайдера больше нет.
                </p>
              </article>

              <article className={styles.settingCard}>
                <h3 className={styles.settingTitle}>Режим показа</h3>
                <p className={styles.settingHint}>
                  Что видит зритель: видео, обложку без видео или только звук.
                </p>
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
                      >
                        <Icon size={15} aria-hidden="true" />
                        {mode.label}
                      </button>
                    );
                  })}
                </div>
              </article>

              <article className={styles.settingCard}>
                <h3 className={styles.settingTitle}>Громкость</h3>
                <p className={styles.settingHint}>
                  Общий уровень звука пульта.
                </p>
                <div className={styles.volumeRow}>
                  <button
                    type="button"
                    className={styles.roundButton}
                    onClick={() => actions?.handleMute()}
                    disabled={controlsDisabled}
                    aria-label={isMuted ? "Включить звук" : "Выключить звук"}
                    aria-pressed={isMuted}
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
              </article>
            </div>
          </section>
        )}
      </main>

      <footer className={styles.dock} aria-label="Мини-плеер">
        <div className={styles.dockTrack}>
          <span className={styles.dockCover}>
            {currentTrack?.artworkUrl ? (
              <img src={currentTrack.artworkUrl} alt="" />
            ) : (
              <Music size={16} aria-hidden="true" />
            )}
          </span>
          <span className={styles.dockBody}>
            <span className={styles.dockName}>{statusTrack}</span>
            <span className={styles.dockMeta}>
              <span className={styles.dockMetaText}>
                {browserTrack
                  ? browserTrack.subtitle
                  : currentTrack
                    ? getAuthorsString(currentTrack.authors)
                    : "Добавьте трек"}
              </span>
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
            </span>
          </span>
        </div>

        <div className={styles.dockTransport}>
          <button
            type="button"
            className={styles.dockButton}
            onClick={() => actions?.handlePlayPrevious()}
            disabled={trackControlsDisabled}
            aria-label="Предыдущий трек"
          >
            <SkipBack size={16} aria-hidden="true" />
          </button>
          <button
            type="button"
            className={styles.dockPlay}
            onClick={() => actions?.handleTogglePlayPause()}
            disabled={trackControlsDisabled}
            aria-label={isPlaying ? "Пауза" : "Воспроизвести"}
          >
            {isPlaying ? (
              <Pause size={16} aria-hidden="true" />
            ) : (
              <Play size={16} aria-hidden="true" />
            )}
          </button>
          <button
            type="button"
            className={styles.dockButton}
            onClick={() => actions?.handleSkip()}
            disabled={trackControlsDisabled}
            aria-label="Следующий трек"
          >
            <SkipForward size={16} aria-hidden="true" />
          </button>
        </div>

        <div className={styles.dockProgress}>
          <span className={styles.dockTime}>{elapsedLabel}</span>
          <div
            className={styles.dockTrackLine}
            role="slider"
            tabIndex={isBrowserTrack ? -1 : 0}
            aria-disabled={isBrowserTrack || undefined}
            aria-label="Прогресс трека"
            {...seekHandlers}
          >
            <span style={{ width: `${Math.round(progressRatio * 100)}%` }} />
          </div>
          <span className={styles.dockTime}>{durationLabel}</span>
        </div>

        <div className={styles.dockVolume}>
          <button
            type="button"
            className={styles.dockButton}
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
          <label className={styles.dockVolumeSlider}>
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
      </footer>

      <AddTrackModal />
    </div>
  );
}
