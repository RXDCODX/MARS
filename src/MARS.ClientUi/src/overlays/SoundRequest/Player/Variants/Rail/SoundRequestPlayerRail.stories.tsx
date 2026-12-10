import type { Meta, StoryObj } from "@storybook/react-vite";

import {
  PlayerStoryStage,
  pausedPlayerStateFixture,
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../__fixtures__";

import { SoundRequestPlayerRail } from "./SoundRequestPlayerRail";

/**
 * Стор засевается прямо в `render`, а не в `beforeRender`: в Storybook 10 этого
 * хука в типах CSF уже нет. Запись в zustand-стор до монтирования детей безопасна
 * и не запускает повторный рендер истории.
 */
const meta: Meta<typeof SoundRequestPlayerRail> = {
  title: "Stream Components/SoundRequest/Player/Variants/Rail",
  component: SoundRequestPlayerRail,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Раскладка «Music-Service Rail»: навигация в левом рейле, крупная карточка текущего трека, справа — что играет дальше. Стор засевается фикстурами, поэтому история работает без бэкенда.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerRail />
      </PlayerStoryStage>
    );
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

/** Пульт играет, в очереди восемь заказов. */
export const Playing: Story = {};

/** Тот же трек на паузе: кнопка Play и статус меняются местами. */
export const Paused: Story = {
  render: () => {
    seedPlayerStore({ playerState: pausedPlayerStateFixture });

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerRail />
      </PlayerStoryStage>
    );
  },
};

/** Пустая очередь: проверяет пустые состояния карточки и списка. */
export const EmptyQueue: Story = {
  render: () => {
    seedEmptyPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestPlayerRail />
      </PlayerStoryStage>
    );
  },
};

/** Узкий кадр 1280×800: проверяет переполнение названия и таблицы. */
export const NarrowFrame: Story = {
  render: () => {
    seedPlayerStore();

    return (
      <PlayerStoryStage width={1280} height={800}>
        <SoundRequestPlayerRail />
      </PlayerStoryStage>
    );
  },
};
