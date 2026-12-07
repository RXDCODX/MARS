import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import Credits from "./Credits";

const meta: Meta<typeof Credits> = {
  title: "OBS Components/Credits",
  component: Credits,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Титры с музыкой и случайным фоном. Событие `Credits` выдаётся кнопкой.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="Credits" variants={[[], []]} label="Credits">
      <Credits />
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
