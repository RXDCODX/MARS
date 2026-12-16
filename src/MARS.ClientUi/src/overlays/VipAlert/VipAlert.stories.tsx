import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import VipAlert from "./VipAlert";

const variants = [
  [{ displayName: "PyroKxnezxz" }],
  [{ displayName: "VeryLongViewerNickname25" }],
];

const meta: Meta<typeof VipAlert> = {
  title: "OBS Components/VipAlert",
  component: VipAlert,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "VIP-алерт: ролик 2trai.mp4 с субтитрами и подстановкой ника. Событие `VipAlert` приходит при выдаче VIP на канале.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="VipAlert" variants={variants} label="VipAlert">
      <VipAlert />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));

    await waitFor(() => {
      const overlay = canvas.getByTestId("obs-vip-alert");

      return overlay.getAttribute("aria-hidden") === "false"
        ? overlay
        : undefined;
    });

    expect(canvas.getByTestId("vip-alert-video")).toBeTruthy();
  },
};
