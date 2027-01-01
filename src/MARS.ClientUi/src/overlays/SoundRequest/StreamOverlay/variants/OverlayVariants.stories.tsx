import type { Meta, StoryObj } from "@storybook/react-vite";

import { PlayerStoryStage } from "../../Player/Variants/__fixtures__";

import type { StreamOverlayVariantId } from "./types";
import { OVERLAY_ORDER, OVERLAY_REGISTRY } from "./registry";
import { StreamOverlayHost } from "./StreamOverlayHost";
import { OVERLAY_STORAGE_KEY } from "./useSelectedOverlay";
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
          "Варианты оформления оверлея для OBS. Тема выбирается на `/sr` и хранится в RootState и localStorage; в самом кадре кнопок нет.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => renderVariant("classic"),
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Classic: Story = { render: () => renderVariant("classic") };
export const Vinyl: Story = { render: () => renderVariant("vinyl") };
export const Cassette: Story = { render: () => renderVariant("cassette") };
export const Polaroid: Story = { render: () => renderVariant("polaroid") };
export const Neon: Story = { render: () => renderVariant("neon") };
export const Pixel: Story = { render: () => renderVariant("pixel") };
export const Terminal: Story = { render: () => renderVariant("terminal") };
export const Poster: Story = { render: () => renderVariant("poster") };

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
