import type { Meta, StoryObj } from "@storybook/react-vite";

import {
  PlayerStoryStage,
  pausedPlayerStateFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerBento } from "./SoundRequestPlayerBento";

const meta: Meta<typeof SoundRequestPlayerBento> = {
  title: "Stream Components/SoundRequest/Player/Variants/Bento",
  component: SoundRequestPlayerBento,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Раскладка «Bento Grid»: шесть плиток разной ширины на одном экране — обложка, «сейчас играет», управление, очередь, история и «далее». Прокручивается только содержимое плиток.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerBento />
      </PlayerStoryStage>
    );
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

/** Пульт играет: все плитки заполнены. */
export const Playing: Story = {};

/** Пауза. */
export const Paused: Story = {
  render: () => {
    seedPlayerStore({ playerState: pausedPlayerStateFixture });

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerBento />
      </PlayerStoryStage>
    );
  },
};

/** Пустая очередь: плитки в пустом состоянии. */
export const EmptyQueue: Story = {
  render: () => {
    seedEmptyPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerBento />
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
        <SoundRequestPlayerBento />
      </PlayerStoryStage>
    );
  },
};
