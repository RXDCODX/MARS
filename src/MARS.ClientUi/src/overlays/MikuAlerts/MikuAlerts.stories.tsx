import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { mikuModule, storyUsers } from "@/overlays/__storybook__/wire";
import useMikuPrizesStore from "@/shared/stores/mikuPrizesStore";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";

import MikuAlerts from "./MikuAlerts";

const variants = [
  [{ module: mikuModule(), user: storyUsers.normal }],
  [
    {
      module: mikuModule({ title: "Snow Miku 2025", japaneseName: "雪ミク" }),
      user: storyUsers.moderator,
    },
  ],
];

const meta: Meta<typeof MikuAlerts> = {
  title: "OBS Components/MikuAlerts",
  component: MikuAlerts,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Алерт рулетки костюмов Мику. Событие `MikuRoll` выдаётся кнопкой, каталог призов приходит из MSW.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="MikuRoll" variants={variants} label="MikuAlerts">
      <MikuAlerts />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await waitFor(
      () =>
        useMikuPrizesStore.getState().status === "ready" &&
        useMikuPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentMikuMessage)
    ).toBeDefined();

    await userEvent.click(canvas.getByTestId("story-next"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().mikuMessages.length)
    ).toBeGreaterThan(0);

    await userEvent.click(canvas.getByTestId("story-clear"));

    await waitFor(
      () =>
        useMikuPrizesStore.getState().status === "ready" &&
        useMikuPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentMikuMessage)
    ).toBeDefined();
  },
};
