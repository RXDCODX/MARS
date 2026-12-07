import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { husband, storyUsers, waifu } from "@/overlays/__storybook__/wire";
import useWaifuPrizesStore from "@/shared/stores/waifuPrizesStore";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";

import WaifuAlerts from "./WaifuAlerts";

const rollVariants = [
  [
    {
      waifu: waifu({ shikiId: "1" }),
      husband: husband(),
      displayName: storyUsers.normal.displayName,
      color: storyUsers.normal.chatColor,
    },
  ],
  [
    {
      waifu: waifu({ shikiId: "2", name: "Кагаминэ Рин" }),
      husband: husband(),
      displayName: storyUsers.moderator.displayName,
      color: storyUsers.moderator.chatColor,
    },
  ],
];

const meta: Meta<typeof WaifuAlerts> = {
  title: "Stream Components/WaifuAlerts",
  component: WaifuAlerts,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Алерты вайфу: рулетка призов, свадьба и напоминание. События выдаются кнопкой, каталог призов приходит из MSW.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Roll: Story = {
  render: () => (
    <OverlayStoryStage
      event="WaifuRoll"
      variants={rollVariants}
      label="WaifuRoll"
    >
      <WaifuAlerts />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await waitFor(
      () =>
        useWaifuPrizesStore.getState().status === "ready" &&
        useWaifuPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentMessage)
    ).toBeDefined();

    await userEvent.click(canvas.getByTestId("story-clear"));

    await waitFor(
      () =>
        useWaifuPrizesStore.getState().status === "ready" &&
        useWaifuPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentMessage)
    ).toBeDefined();
  },
};

export const Wedding: Story = {
  render: () => (
    <OverlayStoryStage
      event="MergeWaifu"
      variants={[
        [
          {
            waifu: waifu({ shikiId: "1" }),
            husband: husband(),
            color: "#845ef7",
          },
        ],
      ]}
      label="MergeWaifu"
    >
      <WaifuAlerts />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(
        () => useOverlayHubStore.getState().currentMessage?.waifu?.isMerged
      )
    ).toBe(true);
  },
};

export const Empty: Story = {
  render: () => <WaifuAlerts />,
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(canvasElement.querySelectorAll('[class*="baza"]').length).toBe(0);
  },
};
