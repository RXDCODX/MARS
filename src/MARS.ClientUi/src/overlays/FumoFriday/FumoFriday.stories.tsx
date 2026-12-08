import type { Meta, StoryObj } from "@storybook/react-vite";
import { userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor, waitForVideoReady } from "@/overlays/__storybook__/waitFor";
import { storyUsers } from "@/overlays/__storybook__/wire";

import { FumoFridayController } from "./FumoFridayController";

const variants = [
  [{ user: storyUsers.normal }],
  [{ user: { ...storyUsers.moderator, displayName: "" } }],
];

const meta: Meta<typeof FumoFridayController> = {
  title: "OBS Components/FumoFriday",
  component: FumoFridayController,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Пятничный фумо-алерт с видео. Событие `FumoFriday` выдаётся кнопкой, а не берётся из текста на странице.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage
      event="FumoFriday"
      variants={variants}
      label="FumoFriday"
    >
      <FumoFridayController />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    await waitFor(() =>
      canvasElement.querySelector(
        '[data-testid="fumo-cirno"], [data-testid="fumo-reimu"]'
      )
    );

    await waitForVideoReady(canvasElement);
  },
};
