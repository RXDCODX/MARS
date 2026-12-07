import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { mikuMonday } from "@/overlays/__storybook__/wire";

import MikuMondayController from "./MikuMondayController";
import useMikuMondayStore from "./store";

const startHub = () => useMikuMondayStore.getState().start();
const stopHub = () => useMikuMondayStore.getState().reset();

const meta: Meta<typeof MikuMondayController> = {
  title: "OBS Components/MikuMonday",
  component: MikuMondayController,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Miku Monday: рулетка треков. Событие `MikuMonday` выдаётся кнопкой через шину, фон `miku.webm` лежит в бандле.",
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
      event="MikuMonday"
      variants={[[mikuMonday()], [mikuMonday({ id: "alert-2" })]]}
      label="MikuMonday"
      setup={startHub}
      teardown={stopHub}
    >
      <MikuMondayController />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useMikuMondayStore.getState().currentAlert)
    ).toBeDefined();

    // Очистить → активировать: стор сбрасывается, подписка на шину должна
    // восстановиться, иначе второй алерт не доходит.
    await userEvent.click(canvas.getByTestId("story-clear"));

    await waitFor(
      () => useMikuMondayStore.getState().currentAlert === undefined
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useMikuMondayStore.getState().currentAlert)
    ).toBeDefined();
  },
};

export const Empty: Story = {
  render: () => <MikuMondayController />,
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(useMikuMondayStore.getState().alerts.length).toBe(0);
    expect(canvasElement).toBeInTheDocument();
  },
};
