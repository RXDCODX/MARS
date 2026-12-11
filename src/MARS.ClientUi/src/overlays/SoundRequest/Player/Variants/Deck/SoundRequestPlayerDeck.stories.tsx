import type { Meta, StoryObj } from "@storybook/react-vite";

import {
  PlayerStoryStage,
  pausedPlayerStateFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerDeck } from "./SoundRequestPlayerDeck";

const meta: Meta<typeof SoundRequestPlayerDeck> = {
  title: "Stream Components/SoundRequest/Player/Variants/Deck",
  component: SoundRequestPlayerDeck,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Раскладка «DJ Console»: дек A с круговым прогрессом и шкалой волны, дек B со следующим заказом, микшер с вертикальным фейдером и VU, ниже — список подсказок.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerDeck />
      </PlayerStoryStage>
    );
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

/** Пульт играет: оба дека заполнены. */
export const Playing: Story = {};

/** Пауза: состояние дека и подсветка меняются. */
export const Paused: Story = {
  render: () => {
    seedPlayerStore({ playerState: pausedPlayerStateFixture });

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerDeck />
      </PlayerStoryStage>
    );
  },
};

/** Пустая очередь: дек B и список подсказок в пустом состоянии. */
export const EmptyQueue: Story = {
  render: () => {
    seedEmptyPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerDeck />
      </PlayerStoryStage>
    );
  },
};

/** Узкий кадр 1280×800. */
export const NarrowFrame: Story = {
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage width={1280} height={800}>
        <SoundRequestPlayerDeck />
      </PlayerStoryStage>
    );
  },
};
