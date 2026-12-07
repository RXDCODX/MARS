import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import PhonkLayoutManager from "./PhonkLayoutManager";

const meta: Meta<typeof PhonkLayoutManager> = {
  title: "OBS Components/PhonkLayout",
  component: PhonkLayoutManager,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Phonk-правка: случайная картинка и трек из локального набора. Событие `PhonkEdit` выдаётся кнопкой.",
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
      event="PhonkEdit"
      variants={[[], [], []]}
      label="PhonkEdit"
    >
      <PhonkLayoutManager />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => canvasElement.querySelector("audio"))
    ).toBeTruthy();
  },
};
