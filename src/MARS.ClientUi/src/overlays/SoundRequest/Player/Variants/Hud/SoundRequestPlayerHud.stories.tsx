import type { Meta, StoryObj } from "@storybook/react-vite";

import {
  PlayerStoryStage,
  pausedPlayerStateFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerHud } from "./SoundRequestPlayerHud";

const meta: Meta<typeof SoundRequestPlayerHud> = {
  title: "Stream Components/SoundRequest/Player/Variants/Hud",
  component: SoundRequestPlayerHud,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Раскладка «Cyberpunk HUD»: панели со срезанными углами, неоновая обводка, скан-линии и моно-типографика. Очередь — поток запросов справа, передача — по центру.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerHud />
      </PlayerStoryStage>
    );
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

/** Пульт играет: неон и скан-линии включены. */
export const Playing: Story = {};

/** Пауза: линия состояния меняется на HOLD. */
export const Paused: Story = {
  render: () => {
    seedPlayerStore({ playerState: pausedPlayerStateFixture });

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerHud />
      </PlayerStoryStage>
    );
  },
};

/** Пустая очередь. */
export const EmptyQueue: Story = {
  render: () => {
    seedEmptyPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerHud />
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
        <SoundRequestPlayerHud />
      </PlayerStoryStage>
    );
  },
};
