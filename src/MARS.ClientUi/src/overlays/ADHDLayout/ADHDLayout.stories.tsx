import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import { ADHDController } from "./ADHDController";

const meta: Meta<typeof ADHDController> = {
  title: "OBS Components/ADHDLayout",
  component: ADHDController,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "ADHD-раскладка с таймером. Событие `Adhd` с числом секунд выдаётся кнопкой.",
      },
    },
  },
  tags: ["autodocs"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage
      event="Adhd"
      variants={[[{ seconds: 15 }], [{ seconds: 60 }]]}
      label="ADHD"
    >
      <ADHDController />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(
        () => () =>
          canvasElement.querySelector('[data-testid="text-adhd-timer-value"]')
      )
    ).toBeTruthy();
  },
};
