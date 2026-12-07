import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { fumo, storyUsers } from "@/overlays/__storybook__/wire";
import useFumoPrizesStore from "@/shared/stores/fumoPrizesStore";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";

import FumoAlerts from "./FumoAlerts";

const variants = [
  [{ fumo: fumo(), user: storyUsers.normal }],
  [
    {
      fumo: fumo({ character: "Reimu", characterTranslit: "Reimu" }),
      user: storyUsers.broadcaster,
    },
  ],
];

const meta: Meta<typeof FumoAlerts> = {
  title: "OBS Components/FumoAlerts",
  component: FumoAlerts,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Алерт рулетки фумо. Событие `FumoRoll` выдаётся кнопкой, каталог призов приходит из MSW.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="FumoRoll" variants={variants} label="FumoAlerts">
      <FumoAlerts />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await waitFor(
      () =>
        useFumoPrizesStore.getState().status === "ready" &&
        useFumoPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentFumoMessage)
    ).toBeDefined();

    await userEvent.click(canvas.getByTestId("story-next"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().fumoMessages.length)
    ).toBeGreaterThan(0);

    await userEvent.click(canvas.getByTestId("story-clear"));

    await waitFor(
      () =>
        useFumoPrizesStore.getState().status === "ready" &&
        useFumoPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentFumoMessage)
    ).toBeDefined();
  },
};
