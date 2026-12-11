import type { Meta, StoryObj } from "@storybook/react-vite";

import {
  PlayerStoryStage,
  pausedPlayerStateFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerFanzine } from "./SoundRequestPlayerFanzine";

const meta: Meta<typeof SoundRequestPlayerFanzine> = {
  title: "Stream Components/SoundRequest/Player/Variants/Fanzine",
  component: SoundRequestPlayerFanzine,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Раскладка «Brutalist Fanzine»: номер самиздата — газетная шапка, крупный заголовок, толстые рамки, нулевые радиусы и жёсткая тень вместо плавных переходов.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerFanzine />
      </PlayerStoryStage>
    );
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

/** Пульт играет. */
export const Playing: Story = {};

/** Пауза: штамп меняется на «ПАУЗА». */
export const Paused: Story = {
  render: () => {
    seedPlayerStore({ playerState: pausedPlayerStateFixture });

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerFanzine />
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
        <SoundRequestPlayerFanzine />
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
        <SoundRequestPlayerFanzine />
      </PlayerStoryStage>
    );
  },
};
