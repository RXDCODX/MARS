import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { FACE_ASSETS } from "@/shared/utils/faceUtils";

import MikuMikuBeamComponent from "./MikuMikuBeamComponent";

const FACE_IMAGES = FACE_ASSETS.filter(face => face.type === "image");

if (FACE_IMAGES.length === 0) {
  throw new Error(
    "MikuMikuBeam.stories: в assets/faces нет статичных изображений — аватарки показать нечем."
  );
}
const BEAM_COLORS = [
  "#FF6B6B",
  "#4ECDC4",
  "#FFD93D",
  "#6C5CE7",
  "#00B894",
  "#0984E3",
  "#E17055",
  "#FD79A8",
];

const beamUsers = Array.from({ length: 20 }, (_, index) => ({
  twitchId: String(2000 + index),
  chatColor: BEAM_COLORS[index % BEAM_COLORS.length],
  profileImageUrl: FACE_IMAGES[index % FACE_IMAGES.length].url,
}));

const variants = [
  [{ users: beamUsers }],
  [{ users: beamUsers.slice(0, 1) }],
  [{ users: beamUsers.slice(0, 5) }],
];

const meta: Meta<typeof MikuMikuBeamComponent> = {
  title: "OBS Components/MikuMikuBeam",
  component: MikuMikuBeamComponent,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Луч Мику Мику с бегущими строками. Событие `MikuMikuBeam` выдаётся кнопкой.",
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
      event="MikuMikuBeam"
      variants={variants}
      label="MikuMikuBeam"
    >
      <MikuMikuBeamComponent />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => canvasElement.querySelector("video"))
    ).toBeTruthy();

    // Бегущие строки с аватарками появляются после TICKER_START_TIME (9.28 с).
    expect(
      await waitFor(() => canvasElement.querySelectorAll("img").length > 0, {
        timeout: 14_000,
      })
    ).toBeTruthy();
  },
};
