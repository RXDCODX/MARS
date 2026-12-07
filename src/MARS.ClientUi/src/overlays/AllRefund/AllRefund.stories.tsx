import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { storyUsers } from "@/overlays/__storybook__/wire";

import AllRefund from "./AllRefundManager";

const variants = [
  [{ user: storyUsers.normal }],
  [{ user: storyUsers.moderator }],
];

const meta: Meta<typeof AllRefund> = {
  title: "OBS Components/AllRefund",
  component: AllRefund,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Таймер полного возврата на 72 секунды и военная сирена. Событие `AllRefund` выдаётся кнопкой.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="AllRefund" variants={variants} label="AllRefund">
      <AllRefund />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    await waitFor(() =>
      canvasElement.textContent?.includes(storyUsers.normal.displayName)
    );

    expect(canvasElement.textContent).toContain(storyUsers.normal.displayName);
  },
};
