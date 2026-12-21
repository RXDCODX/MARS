/* eslint-disable unicorn/no-null -- null в сторе повторяет его реальные типы */
import { beforeEach, describe, expect, it } from "vitest";

import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";

import { usePlayerStore } from "../../stores/usePlayerStore";
import { resolveTrackPlatform } from "../../utils";
import {
  createStoryPlayerActions,
  currentQueueItemFixture,
  emptyPlayerStateFixture,
  historyFixture,
  pausedPlayerStateFixture,
  playerStorySeed,
  playingPlayerStateFixture,
  queueFixture,
} from "./playerFixtures";
import { seedEmptyPlayerStore, seedPlayerStore } from "./seedPlayerStore";

beforeEach(() => {
  usePlayerStore.setState({
    playerState: null,
    queue: [],
    history: [],
    volume: 0,
    loading: false,
    actions: null,
  });
});

describe("playerFixtures: константы", () => {
  it("очередь — 8 элементов с полными полями трека и заказа", () => {
    expect(queueFixture).toHaveLength(8);
    const ids = new Set(queueFixture.map(item => item.id));
    expect(ids.size).toBe(8);
    for (const item of queueFixture) {
      expect(item.track?.id).toBeTruthy();
      expect(item.track?.trackName).toBeTruthy();
      expect(Array.isArray(item.track?.authors)).toBe(true);
      expect(item.track?.duration).toMatch(/^PT/);
      expect(resolveTrackPlatform(item.track)).not.toBeNull();
      expect(item.requestedByTwitchId).toBeTruthy();
      expect(Number.isNaN(Date.parse(item.requestedAt))).toBe(false);
      expect(item.queueOrder).toBeGreaterThanOrEqual(0);
    }
    const queuePlatforms = new Set(
      queueFixture.map(item => resolveTrackPlatform(item.track))
    );
    expect(queuePlatforms).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
  });

  it("история — 4 элемента, не пересекается с очередью по id треков", () => {
    expect(historyFixture).toHaveLength(4);
    const queueTrackIds = new Set(queueFixture.map(item => item.track?.id));
    for (const item of historyFixture) {
      expect(item.track?.trackName).toBeTruthy();
      expect(queueTrackIds.has(item.track?.id)).toBe(false);
    }
    const historyPlatforms = new Set(
      historyFixture.map(item => resolveTrackPlatform(item.track))
    );
    expect(historyPlatforms).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
  });

  it("текущий элемент — Nightcall с заказчиком miku_enjoyer", () => {
    expect(currentQueueItemFixture.id).toBe("queue-current");
    expect(currentQueueItemFixture.track?.trackName).toBe("Nightcall");
    expect(currentQueueItemFixture.requestedByTwitchId).toBe("miku_enjoyer");
    expect(currentQueueItemFixture.queueOrder).toBe(0);
  });

  it("playing/paused/empty состояния различаются только заявленными полями", () => {
    expect(playingPlayerStateFixture.state).toBe(PlayerStateStateEnum.Playing);
    expect(playingPlayerStateFixture.videoState).toBe(
      PlayerStateVideoStateEnum.Video
    );
    expect(playingPlayerStateFixture.volume).toBe(68);
    expect(playingPlayerStateFixture.currentQueueItem).toBe(
      currentQueueItemFixture
    );
    expect(playingPlayerStateFixture.currentTrackProgress).toBe("PT1M42S");

    expect(pausedPlayerStateFixture.state).toBe(PlayerStateStateEnum.Paused);
    expect({
      ...pausedPlayerStateFixture,
      state: PlayerStateStateEnum.Playing,
    }).toEqual(playingPlayerStateFixture);

    expect(emptyPlayerStateFixture.state).toBe(PlayerStateStateEnum.Stopped);
    expect(emptyPlayerStateFixture.currentQueueItem).toBeUndefined();
    expect(emptyPlayerStateFixture.currentQueueItemId).toBeUndefined();
    expect(emptyPlayerStateFixture.currentTrackProgress).toBeUndefined();
    expect(emptyPlayerStateFixture.volume).toBe(
      playingPlayerStateFixture.volume
    );
  });
});

describe("playerStorySeed", () => {
  it("без переопределений отдаёт играющее состояние, очередь, историю и текущий элемент", () => {
    const data = playerStorySeed();
    expect(data.playerState).toBe(playingPlayerStateFixture);
    expect(data.queue).toBe(queueFixture);
    expect(data.history).toBe(historyFixture);
    expect(data.volume).toBe(68);
    expect(data.currentQueueItem).toBe(currentQueueItemFixture);
  });

  it("переопределение playerState меняет громкость по умолчанию и текущий элемент", () => {
    const data = playerStorySeed({ playerState: pausedPlayerStateFixture });
    expect(data.playerState).toBe(pausedPlayerStateFixture);
    expect(data.volume).toBe(pausedPlayerStateFixture.volume);
    expect(data.currentQueueItem).toBe(currentQueueItemFixture);

    const empty = playerStorySeed({ playerState: emptyPlayerStateFixture });
    expect(empty.currentQueueItem).toBeNull();
  });

  it("явные queue/history/volume выигрывают у значений состояния", () => {
    const queue: typeof queueFixture = [];
    const history: typeof historyFixture = [];
    const data = playerStorySeed({
      playerState: pausedPlayerStateFixture,
      queue,
      history,
      volume: 10,
    });
    expect(data.queue).toBe(queue);
    expect(data.history).toBe(history);
    expect(data.volume).toBe(10);
  });
});

describe("createStoryPlayerActions", () => {
  it("возвращает все обработчики; предыдущий трек — no-op", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    for (const function_ of Object.values(actions)) {
      expect(typeof function_).toBe("function");
    }
    const before = usePlayerStore.getState().playerState;
    actions.handlePlayPrevious();
    expect(usePlayerStore.getState().playerState).toBe(before);
  });

  it("toggle play/pause двигает состояние в обе стороны; без состояния — no-op", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    actions.handleTogglePlayPause();
    expect(usePlayerStore.getState().playerState?.state).toBe(
      PlayerStateStateEnum.Paused
    );
    actions.handleTogglePlayPause();
    expect(usePlayerStore.getState().playerState?.state).toBe(
      PlayerStateStateEnum.Playing
    );

    usePlayerStore.setState({ playerState: null });
    actions.handleTogglePlayPause();
    expect(usePlayerStore.getState().playerState).toBeNull();
  });

  it("stop ставит Stopped; без состояния — no-op", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    actions.handleStop();
    expect(usePlayerStore.getState().playerState?.state).toBe(
      PlayerStateStateEnum.Stopped
    );

    usePlayerStore.setState({ playerState: null });
    actions.handleStop();
    expect(usePlayerStore.getState().playerState).toBeNull();
  });

  it("skip с очередью: следующий становится текущим, ушедший уходит в историю", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    const first = usePlayerStore.getState().queue[0];
    const second = usePlayerStore.getState().queue[1];
    actions.handleSkip();
    const state = usePlayerStore.getState();
    expect(state.queue[0]).toBe(second);
    expect(state.history[0]).toBe(first);
    expect(state.playerState?.currentQueueItem).toBe(first);
    expect(state.playerState?.currentQueueItemId).toBe(first?.id);
    expect(state.playerState?.currentTrackProgress).toBe("PT0S");
    expect(state.playerState?.state).toBe(PlayerStateStateEnum.Playing);
  });

  it("skip с пустой очередью останавливает пульт и не трогает историю", () => {
    seedPlayerStore({ queue: [], history: historyFixture });
    const actions = createStoryPlayerActions();
    actions.handleSkip();
    const state = usePlayerStore.getState();
    expect(state.history).toBe(historyFixture);
    expect(state.playerState?.currentQueueItem).toBeUndefined();
    expect(state.playerState?.state).toBe(PlayerStateStateEnum.Stopped);
  });

  it("skip без playerState всё равно сдвигает очередь", () => {
    seedPlayerStore();
    usePlayerStore.setState({ playerState: null });
    const actions = createStoryPlayerActions();
    const first = usePlayerStore.getState().queue[0];
    actions.handleSkip();
    expect(usePlayerStore.getState().queue).not.toContain(first);
    expect(usePlayerStore.getState().playerState).toBeNull();
  });

  it("mute переключает флаг; без состояния — no-op", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    actions.handleMute();
    expect(usePlayerStore.getState().playerState?.isMuted).toBe(true);
    actions.handleMute();
    expect(usePlayerStore.getState().playerState?.isMuted).toBe(false);

    usePlayerStore.setState({ playerState: null });
    actions.handleMute();
    expect(usePlayerStore.getState().playerState).toBeNull();
  });

  it("volume пишет и в стор, и в playerState; без состояния — только в стор", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    actions.handleVolumeChange(33);
    expect(usePlayerStore.getState().volume).toBe(33);
    expect(usePlayerStore.getState().playerState?.volume).toBe(33);

    usePlayerStore.setState({ playerState: null });
    actions.handleVolumeChange(44);
    expect(usePlayerStore.getState().volume).toBe(44);
    expect(usePlayerStore.getState().playerState).toBeNull();
  });

  it("toggle video циклит Video → NoVideo → AudioOnly → Video; без состояния — no-op", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    actions.handleToggleVideoState();
    expect(usePlayerStore.getState().playerState?.videoState).toBe(
      PlayerStateVideoStateEnum.NoVideo
    );
    actions.handleToggleVideoState();
    expect(usePlayerStore.getState().playerState?.videoState).toBe(
      PlayerStateVideoStateEnum.AudioOnly
    );
    actions.handleToggleVideoState();
    expect(usePlayerStore.getState().playerState?.videoState).toBe(
      PlayerStateVideoStateEnum.Video
    );

    usePlayerStore.setState({ playerState: null });
    actions.handleToggleVideoState();
    expect(usePlayerStore.getState().playerState).toBeNull();
  });

  it("setVideoState ставит режим напрямую, тот же режим и null — no-op", () => {
    seedPlayerStore();
    const actions = createStoryPlayerActions();
    const before = usePlayerStore.getState().playerState;
    actions.handleSetVideoState(PlayerStateVideoStateEnum.Video);
    expect(usePlayerStore.getState().playerState).toBe(before);

    actions.handleSetVideoState(PlayerStateVideoStateEnum.AudioOnly);
    expect(usePlayerStore.getState().playerState?.videoState).toBe(
      PlayerStateVideoStateEnum.AudioOnly
    );

    usePlayerStore.setState({ playerState: null });
    actions.handleSetVideoState(PlayerStateVideoStateEnum.NoVideo);
    expect(usePlayerStore.getState().playerState).toBeNull();
  });
});

describe("seedPlayerStore / seedEmptyPlayerStore", () => {
  it("seedPlayerStore по умолчанию засевает стор и рабочие actions", () => {
    seedPlayerStore();
    const state = usePlayerStore.getState();
    expect(state.playerState).toBe(playingPlayerStateFixture);
    expect(state.queue).toBe(queueFixture);
    expect(state.history).toBe(historyFixture);
    expect(state.volume).toBe(68);
    expect(state.loading).toBe(false);
    expect(state.actions).toBeTruthy();

    state.actions?.handleTogglePlayPause();
    expect(usePlayerStore.getState().playerState?.state).toBe(
      PlayerStateStateEnum.Paused
    );
  });

  it("seedPlayerStore применяет переопределения", () => {
    seedPlayerStore({
      playerState: pausedPlayerStateFixture,
      queue: [],
      history: [],
      volume: 5,
    });
    const state = usePlayerStore.getState();
    expect(state.playerState?.state).toBe(PlayerStateStateEnum.Paused);
    expect(state.queue).toEqual([]);
    expect(state.volume).toBe(5);
  });

  it("seedEmptyPlayerStore: остановленный пульт, пустые очередь и история", () => {
    seedEmptyPlayerStore();
    const state = usePlayerStore.getState();
    expect(state.playerState).toBe(emptyPlayerStateFixture);
    expect(state.playerState?.state).toBe(PlayerStateStateEnum.Stopped);
    expect(state.queue).toEqual([]);
    expect(state.history).toEqual([]);
    expect(state.actions).toBeTruthy();
  });
});
