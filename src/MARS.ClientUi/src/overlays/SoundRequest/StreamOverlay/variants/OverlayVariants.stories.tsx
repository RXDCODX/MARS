import type { Meta, StoryObj } from "@storybook/react-vite";

import { PlayerStoryStage } from "../../Player/Variants/__fixtures__";

import { OVERLAY_STORAGE_KEY } from "./useSelectedOverlay";
import { StreamOverlayHost } from "./StreamOverlayHost";
import { OVERLAY_ORDER, OVERLAY_REGISTRY } from "./registry";
import type { StreamOverlayVariantId } from "./types";
import { seedOverlayStore } from "./__fixtures__/seedOverlayStore";

const setStoredVariant = (variant: StreamOverlayVariantId | undefined) => {
  if (variant === undefined) {
    window.localStorage.removeItem(OVERLAY_STORAGE_KEY);
    return;
  }

  window.localStorage.setItem(OVERLAY_STORAGE_KEY, variant);
};

const renderVariant = (variant: StreamOverlayVariantId) => {
  setStoredVariant(variant);
  seedOverlayStore();

  return (
    <PlayerStoryStage>
      <StreamOverlayHost />
    </PlayerStoryStage>
  );
};

const meta: Meta<typeof StreamOverlayHost> = {
  title: "Stream Components/SoundRequest/StreamOverlay/Variants",
  component: StreamOverlayHost,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Варианты оформления оверлея для OBS: от титра в углу до панели сбоку. Выбор хранится в localStorage и в ?overlay=, кнопка в кадре гаснет через 2,5 секунды бездействия.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => renderVariant("classic"),
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Classic: Story = { render: () => renderVariant("classic") };
export const LowerThird: Story = { render: () => renderVariant("lower-third") };
export const CornerCard: Story = { render: () => renderVariant("corner-card") };
export const Ticker: Story = { render: () => renderVariant("ticker") };
export const HeaderBar: Story = { render: () => renderVariant("header-bar") };
export const SplitPanel: Story = { render: () => renderVariant("split-panel") };
export const BlurStage: Story = { render: () => renderVariant("blur-stage") };
export const MinimalChip: Story = {
  render: () => renderVariant("minimal-chip"),
};

/** Список вариантов открыт: проверяет панель переключателя. */
export const SwitcherOpen: Story = {
  render: () => renderVariant("lower-third"),
  play: async ({ canvasElement }) => {
    const trigger = canvasElement.querySelector<HTMLButtonElement>(
      '[data-testid="sr-overlay-switcher"] button'
    );

    trigger?.click();

    await new Promise(resolve => setTimeout(resolve, 150));
  },
};

/** Пустой эфир: подсказки команд вместо плашки. */
export const Idle: Story = {
  render: () => {
    setStoredVariant("lower-third");
    seedOverlayStore({ withTrack: false });

    return (
      <PlayerStoryStage>
        <StreamOverlayHost />
      </PlayerStoryStage>
    );
  },
};

/** Реестр и порядок не разошлись — история ловит расхождение. */
export const RegistrySanity: Story = {
  render: () => (
    <div style={{ padding: 20, color: "#e8edf5", fontFamily: "monospace" }}>
      {OVERLAY_ORDER.map(variantId => (
        <div key={variantId}>
          {variantId} → {OVERLAY_REGISTRY[variantId].label}
        </div>
      ))}
    </div>
  ),
};
