import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import MichaelJackson from "./MichaelJackson";

const meta: Meta<typeof MichaelJackson> = {
  title: "OBS Components/MichaelJackson",
  component: MichaelJackson,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Очередь видео Майкла Джексона. Событие `MichaelJackson` выдаётся кнопкой.",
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
      event="MichaelJackson"
      variants={[[], []]}
      label="MichaelJackson"
    >
      <MichaelJackson />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => canvasElement.querySelector("video"))
    ).toBeTruthy();
  },
};
