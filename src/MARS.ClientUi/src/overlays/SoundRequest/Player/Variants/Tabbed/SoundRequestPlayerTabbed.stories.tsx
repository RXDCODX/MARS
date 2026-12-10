import type { Meta, StoryObj } from "@storybook/react-vite";

import {
  PlayerStoryStage,
  pausedPlayerStateFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerTabbed } from "./SoundRequestPlayerTabbed";

const meta: Meta<typeof SoundRequestPlayerTabbed> = {
  title: "Stream Components/SoundRequest/Player/Variants/Tabbed",
  component: SoundRequestPlayerTabbed,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Раскладка «Tabbed Dashboard»: верхние вкладки «Сейчас / Очередь / История / Настройки» и постоянный нижний док с мини-плеером.",
      },
    },
  },
  tags: ["autodocs"],
  args: {},
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerTabbed />
      </PlayerStoryStage>
    );
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

/** Пульт играет, открыта вкладка «Сейчас». */
export const Playing: Story = {};

/** Вкладка «Очередь»: таблица заказов с действиями. */
export const QueueScreen: Story = {
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerTabbed initialTab="queue" />
      </PlayerStoryStage>
    );
  },
};

/** Вкладка «История»: сетка карточек с обложками. */
export const HistoryScreen: Story = {
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerTabbed initialTab="history" />
      </PlayerStoryStage>
    );
  },
};

/** Тот же трек на паузе. */
export const Paused: Story = {
  render: () => {
    seedPlayerStore({ playerState: pausedPlayerStateFixture });

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerTabbed />
      </PlayerStoryStage>
    );
  },
};

/** Остановленный пульт с пустой очередью. */
export const EmptyQueue: Story = {
  render: () => {
    seedEmptyPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerTabbed />
      </PlayerStoryStage>
    );
  },
};

/** Узкий кадр 1280×800: на нём скрывается колонка заказчика. */
export const NarrowFrame: Story = {
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage width={1280} height={800}>
        <SoundRequestPlayerTabbed />
      </PlayerStoryStage>
    );
  },
};
