import { prizeImages, storyMedia } from "@/overlays/__storybook__/media";
import type { BaseTrackInfo, PlayerState, QueueItem } from "@/shared/api";
import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";

import type { PlayerActions } from "../../stores/usePlayerStore";
import { usePlayerStore } from "../../stores/usePlayerStore";

/**
 * Данные для историй раскладок пульта.
 *
 * Набор намеренно длинный и «неудобный»: длинное название, несколько
 * исполнителей, трек с часами в длительности и заказчик, который заказал два
 * трека подряд. На коротких красивых данных раскладка выглядит хорошо всегда, а
 * ломается на реальной очереди.
 */
const artwork = [
  prizeImages.miku[0],
  prizeImages.frogs[1],
  prizeImages.waifus[0],
  prizeImages.fumos[2],
  storyMedia.image1,
  prizeImages.waifus[2],
  prizeImages.frogs[0],
  storyMedia.image2,
  prizeImages.fumos[0],
  prizeImages.miku[2],
  prizeImages.frogs[2],
];

const TRACK_BLUEPRINTS = [
  {
    trackName: "Nightcall",
    title: "Nightcall",
    authors: ["Kavinsky"],
    duration: "PT4M18S",
    url: "https://www.youtube.com/watch?v=MV_3Dpw-BRY",
    videoId: "MV_3Dpw-BRY",
  },
  {
    trackName: "Плачу на техно",
    title: "Плачу на техно",
    authors: ["Cream Soda", "Хлеб"],
    duration: "PT2M47S",
    url: "https://www.youtube.com/watch?v=4xO4g5b6v1A",
    videoId: "4xO4g5b6v1A",
  },
  {
    trackName: "Blinding Lights",
    title: "Blinding Lights",
    authors: ["The Weeknd"],
    duration: "PT3M20S",
    url: "https://soundcloud.com/theweeknd/blinding-lights",
    videoId: "soundcloud:1845123456",
  },
  {
    trackName: "Resonance",
    title: "Resonance",
    authors: ["HOME"],
    duration: "PT3M32S",
    url: "https://music.yandex.ru/album/4409193/track/35561742",
    videoId: "yandexmusic:35561742",
  },
  {
    trackName: "Кукла колдуна",
    title: "Кукла колдуна",
    authors: ["Король и Шут"],
    duration: "PT4M05S",
    url: "https://www.youtube.com/watch?v=6X9v0a1Yd4c",
    videoId: "6X9v0a1Yd4c",
  },
  {
    trackName: "Harder, Better, Faster, Stronger",
    title: "Harder, Better, Faster, Stronger",
    authors: ["Daft Punk"],
    duration: "PT3M45S",
    url: "https://soundcloud.com/daft-punk/harder-better-faster-stronger",
    videoId: "soundcloud:24567890",
  },
  {
    trackName: "Полёт над гнездом кукушки",
    title: "Полёт над гнездом кукушки",
    authors: ["Каспийский Груз"],
    duration: "PT3M58S",
    url: "https://www.youtube.com/watch?v=1r2y6Kc8u0g",
    videoId: "1r2y6Kc8u0g",
  },
  {
    trackName: "Midnight City",
    title: "Midnight City",
    authors: ["M83"],
    duration: "PT4M03S",
    url: "https://music.yandex.com/album/1683476/track/17507906",
    videoId: "yandexmusic:17507906",
  },
  {
    trackName: "Тёмная ночь (live, полная версия с оркестром и хором)",
    title: "Тёмная ночь",
    authors: ["Марк Бернес", "Оркестр радио"],
    duration: "PT1H02M11S",
    url: "https://www.youtube.com/watch?v=0V1b3c9yG4w",
    videoId: "0V1b3c9yG4w",
  },
  {
    trackName: "Sonne",
    title: "Sonne",
    authors: ["Rammstein"],
    duration: "PT4M32S",
    url: "https://soundcloud.com/rammstein/sonne",
    videoId: "soundcloud:300123456",
  },
  {
    trackName: "Город под подошвой",
    title: "Город под подошвой",
    authors: ["Oxxxymiron"],
    duration: "PT3M12S",
    url: "https://music.yandex.ru/album/2141325/track/19779488",
    videoId: "yandexmusic:19779488",
  },
];

const REQUESTERS = [
  "nagibator_228",
  "miku_enjoyer",
  "kotleta_bez_myasa",
  "vhlam",
  "sad_girl_2003",
  "deadtune",
  "pixel_punk",
  "zxc_master",
];

const BASE_TIMESTAMP = Date.parse("2026-12-10T18:00:00.000Z");

const buildTrack = (index: number): BaseTrackInfo => {
  const blueprint = TRACK_BLUEPRINTS[index % TRACK_BLUEPRINTS.length];

  return {
    id: `track-${index + 1}`,
    trackName: blueprint.trackName,
    title: blueprint.title,
    authors: blueprint.authors,
    duration: blueprint.duration,
    url: blueprint.url,
    artworkUrl: artwork[index % artwork.length],
    videoId: blueprint.videoId,
    lastTimePlays: new Date(BASE_TIMESTAMP).toISOString(),
    cacheStatus: "none",
    isDeleted: false,
    createdAt: new Date(BASE_TIMESTAMP).toISOString(),
    updatedAt: new Date(BASE_TIMESTAMP).toISOString(),
  };
};

const buildQueueItem = (index: number, requestedAtOffsetMinutes: number) => {
  const track = buildTrack(index);

  return {
    id: `queue-${index + 1}`,
    trackId: track.id,
    track,
    queueOrder: index,
    requestedByTwitchId: REQUESTERS[index % REQUESTERS.length],
    requestedByDisplayName: REQUESTERS[index % REQUESTERS.length],
    requestedAt: new Date(
      BASE_TIMESTAMP + requestedAtOffsetMinutes * 60_000
    ).toISOString(),
  } satisfies QueueItem;
};

/** 8 заказов в очереди: достаточно, чтобы проверить скролл и плотность строк. */
export const queueFixture: QueueItem[] = Array.from({ length: 8 }, (_, index) =>
  buildQueueItem(index + 1, 3 + index * 4)
);

/** 4 сыгранных трека для вкладки истории. */
export const historyFixture: QueueItem[] = Array.from(
  { length: 4 },
  (_, index) => buildQueueItem(index + 9, -20 - index * 7)
);

export const currentQueueItemFixture: QueueItem = {
  ...buildQueueItem(0, 0),
  id: "queue-current",
  requestedByTwitchId: "miku_enjoyer",
  requestedByDisplayName: "miku_enjoyer",
  queueOrder: 0,
};

/** Пульт в состоянии «играет», с реальной очередью и историей. */
export const playingPlayerStateFixture: PlayerState = {
  id: "player-state-1",
  stateVersion: "state-version-1",
  currentQueueItemId: currentQueueItemFixture.id,
  currentTrackProgress: "PT1M42S",
  seekRevision: 1,
  volumeRevision: 1,
  state: PlayerStateStateEnum.Playing,
  videoState: PlayerStateVideoStateEnum.Video,
  isMuted: false,
  pausedByMute: false,
  volume: 68,
  currentQueueItem: currentQueueItemFixture,
};

/** Тот же трек, но пульт на паузе. */
export const pausedPlayerStateFixture: PlayerState = {
  ...playingPlayerStateFixture,
  state: PlayerStateStateEnum.Paused,
};

/** Пустая очередь: проверяет пустые состояния плиток и списков. */
export const emptyPlayerStateFixture: PlayerState = {
  ...playingPlayerStateFixture,
  currentQueueItemId: undefined,
  currentTrackProgress: undefined,
  currentQueueItem: undefined,
  state: PlayerStateStateEnum.Stopped,
};

export interface PlayerStorySeed {
  playerState?: PlayerState;
  queue?: QueueItem[];
  history?: QueueItem[];
  volume?: number;
}

export interface PlayerStoryData extends Required<PlayerStorySeed> {
  currentQueueItem: QueueItem | null;
}

export const playerStorySeed = (
  overrides: PlayerStorySeed = {}
): PlayerStoryData => {
  const playerState = overrides.playerState ?? playingPlayerStateFixture;

  return {
    playerState,
    queue: overrides.queue ?? queueFixture,
    history: overrides.history ?? historyFixture,
    volume: overrides.volume ?? playerState.volume,
    currentQueueItem: playerState.currentQueueItem ?? null,
  };
};

/**
 * Действия для историй: меняют стор локально, без SignalR и бэкенда.
 *
 * Без них кнопки раскладки в Storybook выключены (`actions === null`), и
 * проверить наведение, фокус и нажатие в браузере нельзя.
 */
export const createStoryPlayerActions = (): PlayerActions => ({
  handlePlayPrevious: () => {},
  handleTogglePlayPause: () => {
    const current = usePlayerStore.getState().playerState;

    if (!current) return;

    usePlayerStore.setState({
      playerState: {
        ...current,
        state:
          current.state === PlayerStateStateEnum.Playing
            ? PlayerStateStateEnum.Paused
            : PlayerStateStateEnum.Playing,
      },
    });
  },
  handleStop: () => {
    const current = usePlayerStore.getState().playerState;

    if (!current) return;

    usePlayerStore.setState({
      playerState: { ...current, state: PlayerStateStateEnum.Stopped },
    });
  },
  handleSkip: () => {
    const state = usePlayerStore.getState();
    const [next, ...rest] = state.queue;

    usePlayerStore.setState({
      queue: rest,
      history: next ? [next, ...state.history].slice(0, 5) : state.history,
      playerState: state.playerState
        ? {
            ...state.playerState,
            currentQueueItem: next ?? undefined,
            currentQueueItemId: next?.id,
            currentTrackProgress: "PT0S",
            state: next
              ? state.playerState.state
              : PlayerStateStateEnum.Stopped,
          }
        : state.playerState,
    });
  },
  handleMute: () => {
    const current = usePlayerStore.getState().playerState;

    if (!current) return;

    usePlayerStore.setState({
      playerState: { ...current, isMuted: !current.isMuted },
    });
  },
  handleVolumeChange: (volume: number) => {
    const current = usePlayerStore.getState().playerState;

    usePlayerStore.setState({
      volume,
      playerState: current ? { ...current, volume } : current,
    });
  },
  handleToggleVideoState: () => {
    const current = usePlayerStore.getState().playerState;

    if (!current) return;

    const nextVideoState =
      current.videoState === PlayerStateVideoStateEnum.Video
        ? PlayerStateVideoStateEnum.NoVideo
        : current.videoState === PlayerStateVideoStateEnum.NoVideo
          ? PlayerStateVideoStateEnum.AudioOnly
          : PlayerStateVideoStateEnum.Video;

    usePlayerStore.setState({
      playerState: { ...current, videoState: nextVideoState },
    });
  },
  handleSetVideoState: nextVideoState => {
    const current = usePlayerStore.getState().playerState;

    if (!current || current.videoState === nextVideoState) return;

    usePlayerStore.setState({
      playerState: { ...current, videoState: nextVideoState },
    });
  },
});
