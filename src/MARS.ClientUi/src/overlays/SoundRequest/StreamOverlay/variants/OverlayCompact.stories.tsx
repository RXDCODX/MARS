import type { Meta, StoryObj } from "@storybook/react-vite";

import { OVERLAY_STORAGE_KEY } from "./useSelectedOverlay";
import { StreamOverlayHost } from "./StreamOverlayHost";
import { seedOverlayStore } from "./__fixtures__/seedOverlayStore";
import type { StreamOverlayVariantId } from "./types";

/**
 * Кадр OBS-источника: виджет живёт в углу сцены, до 400×400.
 *
 * Истории полноэкранные, потому что кадр задаёт вьюпорт: в OBS браузер-источник
 * сам является окном 400×400, и все медиазапросы считаются от него. Скриншоты
 * снимаются с вьюпортом 400×400 — так же, как виджет живёт на стриме.
 */
const renderCompact = (variant: StreamOverlayVariantId) => {
  window.localStorage.setItem(OVERLAY_STORAGE_KEY, variant);
  seedOverlayStore();

  return <StreamOverlayHost />;
};

const meta: Meta<typeof StreamOverlayHost> = {
  title: "Stream Components/SoundRequest/StreamOverlay/Compact",
  component: StreamOverlayHost,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Те же варианты оверлея в реальном кадре OBS-источника: 400×400 в углу сцены. Смотрите историю в окне 400×400 — именно в таком размере виджет попадает в сцену.",
      },
    },
  },
  tags: ["autodocs"],
  render: () => renderCompact("lower-third"),
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Classic: Story = { render: () => renderCompact("classic") };
export const LowerThird: Story = { render: () => renderCompact("lower-third") };
export const CornerCard: Story = { render: () => renderCompact("corner-card") };
export const Ticker: Story = { render: () => renderCompact("ticker") };
export const HeaderBar: Story = { render: () => renderCompact("header-bar") };
export const SplitPanel: Story = { render: () => renderCompact("split-panel") };
export const BlurStage: Story = { render: () => renderCompact("blur-stage") };
export const MinimalChip: Story = {
  render: () => renderCompact("minimal-chip"),
};
