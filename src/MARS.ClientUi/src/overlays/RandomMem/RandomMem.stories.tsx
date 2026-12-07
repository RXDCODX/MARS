import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { storyMedia } from "@/overlays/__storybook__/media";
import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { alertMedia } from "@/overlays/__storybook__/wire";
import { MediaAlertPriority, MediaType } from "@/shared/api";

import RandomMem from "./RandomMem";

const variants = [
  [alertMedia({ type: MediaType.Image, filePath: storyMedia.image1 })],
  [
    alertMedia({
      type: MediaType.Video,
      filePath: storyMedia.video1,
      duration: 60,
    }),
  ],
  [
    alertMedia({
      type: MediaType.Image,
      filePath: storyMedia.image2,
      text: "Длинный текст в рандомном меме",
    }),
  ],
  [
    alertMedia({
      type: MediaType.Image,
      filePath: storyMedia.image1,
      priority: MediaAlertPriority.High,
    }),
  ],
];

const meta: Meta<typeof RandomMem> = {
  title: "Stream Components/RandomMem",
  component: RandomMem,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Случайный мем. Событие хаба `RandomMem` выдаётся кнопкой — так же, как его присылает сервер после награды.",
      },
    },
  },
  tags: ["autodocs"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="RandomMem" variants={variants} label="RandomMem">
      <RandomMem />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const activate = canvas.getByTestId("story-activate");

    expect(activate).toBeInTheDocument();

    await userEvent.click(activate);

    expect(
      await waitFor(() => () => canvasElement.querySelector("img, video"))
    ).toBeTruthy();

    await userEvent.click(canvas.getByTestId("story-next"));

    expect(
      await waitFor(() => () => canvasElement.querySelector("video"))
    ).toBeTruthy();
  },
};
