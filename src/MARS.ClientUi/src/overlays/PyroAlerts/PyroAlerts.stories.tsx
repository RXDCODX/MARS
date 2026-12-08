import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { storyMedia } from "@/overlays/__storybook__/media";
import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import {
  waitForImageLoaded,
  waitForVideoReady,
} from "@/overlays/__storybook__/waitFor";
import { alertMedia } from "@/overlays/__storybook__/wire";
import { MediaAlertPriority, MediaType } from "@/shared/api";

import PyroAlerts from "./PyroAlerts";

const variants = [
  [
    alertMedia({
      type: MediaType.Image,
      filePath: storyMedia.image1,
      text: "Алерт с картинкой",
    }),
  ],
  [
    alertMedia({
      type: MediaType.Video,
      filePath: storyMedia.video2,
      duration: 30,
      text: "Алерт с видео",
    }),
  ],
  [
    alertMedia({
      type: MediaType.Image,
      filePath: storyMedia.image2,
      text: "Высокий приоритет",
      priority: MediaAlertPriority.High,
    }),
  ],
];

const meta: Meta<typeof PyroAlerts> = {
  title: "Stream Components/PyroAlerts",
  component: PyroAlerts,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Очередь алертов с изображением, видео и звуком. Событие `Alert` выдаётся кнопкой.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="Alert" variants={variants} label="PyroAlerts">
      <PyroAlerts />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    expect(canvas.getByTestId("story-activate")).toBeInTheDocument();

    await userEvent.click(canvas.getByTestId("story-activate"));

    await waitForImageLoaded(canvasElement);

    await userEvent.click(canvas.getByTestId("story-next"));

    await waitForVideoReady(canvasElement);
  },
};

export const Batch: Story = {
  render: () => (
    <OverlayStoryStage
      event="Alerts"
      variants={[
        [
          {
            media: [
              alertMedia({ type: MediaType.Image, filePath: storyMedia.image1 })
                .media,
              alertMedia({ type: MediaType.Image, filePath: storyMedia.image2 })
                .media,
            ],
          },
        ],
      ]}
      label="PyroAlerts (пакет)"
    >
      <PyroAlerts />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    await waitForImageLoaded(canvasElement);
  },
};

export const Empty: Story = {
  render: () => <PyroAlerts />,
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(canvasElement.querySelectorAll('[class*="media"]').length).toBe(0);
  },
};
