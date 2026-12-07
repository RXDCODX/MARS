import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import TikTokLayoutManager from "./TikTokLayoutManager";

const variants = [
  [{ guid: "tiktok-1", text: "Первый большой эдит" }],
  [
    {
      guid: "tiktok-2",
      text: "Второй эдит с длинным текстом для проверки переноса",
    },
  ],
];

const meta: Meta<typeof TikTokLayoutManager> = {
  title: "OBS Components/TikTokBigEdit",
  component: TikTokLayoutManager,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "TikTok-эдит: шаблон с треком из локального набора. Событие `TikTokEdit` выдаётся кнопкой.",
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
      event="TikTokEdit"
      variants={variants}
      label="TikTokEdit"
    >
      <TikTokLayoutManager />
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
