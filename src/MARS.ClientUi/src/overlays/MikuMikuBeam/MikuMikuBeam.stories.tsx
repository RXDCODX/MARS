import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import MikuMikuBeamComponent from "./MikuMikuBeamComponent";

const variants = [
  [{ users: [{ twitchId: "1001", chatColor: "#FF7F50" }] }],
  [
    {
      users: [
        { twitchId: "1001", chatColor: "#FF7F50" },
        { twitchId: "1002", chatColor: "#51cf66" },
        { twitchId: "1003", chatColor: "#845ef7" },
      ],
    },
  ],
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
  },
};
