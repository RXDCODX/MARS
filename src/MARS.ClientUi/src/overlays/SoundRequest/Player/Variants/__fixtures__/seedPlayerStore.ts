import { usePlayerStore } from "../../stores/usePlayerStore";

import {
  createStoryPlayerActions,
  emptyPlayerStateFixture,
  playerStorySeed,
  type PlayerStorySeed,
} from "./playerFixtures";

/**
 * Засев стора плеера для историй.
 *
 * Вызывать из `beforeRender` истории: тогда стор обновлён до первого рендера
 * раскладки, и она не успевает показать пустое состояние.
 */
export const seedPlayerStore = (seed: PlayerStorySeed = {}): void => {
  const data = playerStorySeed(seed);

  usePlayerStore.setState({
    playerState: data.playerState,
    queue: data.queue,
    history: data.history,
    volume: data.volume,
    loading: false,
    actions: createStoryPlayerActions(),
  });
};

/** Пустая очередь и остановленный пульт. */
export const seedEmptyPlayerStore = (): void => {
  seedPlayerStore({
    playerState: emptyPlayerStateFixture,
    queue: [],
    history: [],
  });
};
