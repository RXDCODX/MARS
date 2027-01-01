import type { Meta, StoryObj } from "@storybook/react-vite";

import { PlayerStateVideoStateEnum } from "@/shared/api";

import type { StreamOverlayVariantId } from "./types";
import { StreamOverlayHost } from "./StreamOverlayHost";
import { OVERLAY_STORAGE_KEY } from "./useSelectedOverlay";
import { seedOverlayStore } from "./__fixtures__/seedOverlayStore";

/**
 * Кадр OBS-источника: виджет живёт в углу сцены, до 400×400.
 *
 * Истории полноэкранные, потому что кадр задаёт вьюпорт: в OBS браузер-источник
 * сам является окном 400×400, и все размеры считаются от него. Скриншоты
 * снимаются с вьюпортом 400×400 — так же, как виджет живёт на стриме.
 */
const renderCompact = (
  variant: StreamOverlayVariantId,
  videoState: PlayerStateVideoStateEnum = PlayerStateVideoStateEnum.Video
) => {
  window.localStorage.setItem(OVERLAY_STORAGE_KEY, variant);
  seedOverlayStore({ videoState });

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
  render: () => renderCompact("vinyl"),
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Classic: Story = { render: () => renderCompact("classic") };
export const Vinyl: Story = { render: () => renderCompact("vinyl") };
export const Cassette: Story = { render: () => renderCompact("cassette") };
export const Polaroid: Story = { render: () => renderCompact("polaroid") };
export const Neon: Story = { render: () => renderCompact("neon") };
export const Pixel: Story = { render: () => renderCompact("pixel") };
export const Terminal: Story = { render: () => renderCompact("terminal") };
export const Poster: Story = { render: () => renderCompact("poster") };

/** Без видео: вместо кадра — плашка на прозрачном фоне. */
export const NoVideo: Story = {
  render: () => renderCompact("neon", PlayerStateVideoStateEnum.NoVideo),
};

/** Только аудио: кадр полностью прозрачный, в нём нет ни одного элемента. */
export const AudioOnly: Story = {
  render: () => renderCompact("neon", PlayerStateVideoStateEnum.AudioOnly),
};
