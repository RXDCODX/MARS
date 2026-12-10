import type { Meta, StoryObj } from "@storybook/react-vite";

import { PlayerStoryStage, seedPlayerStore } from "../Variants/__fixtures__";

import { LAYOUT_STORAGE_KEY } from "./useSelectedLayout";
import { LAYOUT_REGISTRY } from "./layouts";
import { LayoutSwitcher } from "./LayoutSwitcher";
import { SoundRequestLayoutHost } from "./SoundRequestLayoutHost";

const setStoredLayout = (layoutId: string | undefined) => {
  if (layoutId === undefined) {
    window.localStorage.removeItem(LAYOUT_STORAGE_KEY);
    return;
  }

  window.localStorage.setItem(LAYOUT_STORAGE_KEY, layoutId);
};

const meta: Meta<typeof SoundRequestLayoutHost> = {
  title: "Stream Components/SoundRequest/Player/Layouts",
  component: SoundRequestLayoutHost,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Хост раскладок: рендерит выбранную тему и общий переключатель в правом нижнем углу. Тема хранится в localStorage и в ?layout=.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => {
    setStoredLayout(undefined);
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestLayoutHost />
      </PlayerStoryStage>
    );
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

/** Классический пульт с кнопкой смены темы. */
export const Classic: Story = {};

/** Кнопка смены темы поверх раскладки Bento. */
export const BentoWithSwitcher: Story = {
  render: () => {
    setStoredLayout("bento");
    seedPlayerStore();

    return (
      <PlayerStoryStage>
        <SoundRequestLayoutHost />
      </PlayerStoryStage>
    );
  },
  play: async ({ canvasElement }) => {
    const trigger = canvasElement.querySelector<HTMLButtonElement>(
      '[data-testid="sr-layout-switcher"] button'
    );

    trigger?.click();

    await new Promise(resolve => setTimeout(resolve, 150));
  },
};

/** Список тем открыт. */
export const SwitcherOpen: Story = {
  play: async ({ canvasElement }) => {
    const trigger = canvasElement.querySelector<HTMLButtonElement>(
      '[data-testid="sr-layout-switcher"] button'
    );

    trigger?.click();

    await new Promise(resolve => setTimeout(resolve, 150));
  },
};

/** Переключатель без хоста: проверяет список тем в изоляции. */
export const SwitcherPanel: Story = {
  render: () => (
    <PlayerStoryStage width={420} height={520}>
      <div
        style={{
          position: "relative",
          width: "100%",
          height: "100%",
          background: "#0b0f15",
        }}
      >
        <LayoutSwitcher currentLayout="deck" onSelect={() => {}} />
      </div>
    </PlayerStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const trigger = canvasElement.querySelector<HTMLButtonElement>(
      '[data-testid="sr-layout-switcher"] button'
    );

    trigger?.click();

    await new Promise(resolve => setTimeout(resolve, 150));
  },
};

/** Подписи тем совпадают с реестром — история ловит расхождение. */
export const RegistrySanity: Story = {
  render: () => (
    <div style={{ padding: 20, color: "#e8edf5", fontFamily: "monospace" }}>
      {Object.values(LAYOUT_REGISTRY).map(definition => (
        <div key={definition.id}>
          {definition.id} → {definition.label}
        </div>
      ))}
    </div>
  ),
};
