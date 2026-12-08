import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { frog, storyUsers } from "@/overlays/__storybook__/wire";
import useFrogPrizesStore from "@/shared/stores/frogPrizesStore";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";

import FrogAlerts from "./FrogAlerts";

const variants = [
  [{ frog: frog({ pid: 1 }), user: storyUsers.normal }],
  [
    {
      frog: frog({ pid: 999, commonName: "Рогатка" }),
      user: storyUsers.moderator,
    },
  ],
];

const meta: Meta<typeof FrogAlerts> = {
  title: "OBS Components/FrogAlerts",
  component: FrogAlerts,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Алерт рулетки жаб. Событие `FrogRoll` выдаётся кнопкой, каталог призов приходит из MSW.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="FrogRoll" variants={variants} label="FrogAlerts">
      <FrogAlerts />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    // Каталог призов должен реально загрузиться через MSW: без него рулетка
    // не крутится, и плашка уходит в фолбэк.
    await waitFor(
      () =>
        useFrogPrizesStore.getState().status === "ready" &&
        useFrogPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentFrogMessage)
    ).toBeDefined();

    // Библиотека не наполняет ленту сама: на трёх карточках каталога спин
    // сдвигает её на пару сотен пикселей за 20 секунд и выглядит зависшим.
    expect(
      await waitFor(
        () =>
          canvasElement.querySelectorAll('[data-testid="waifu-prize-item"]')
            .length
      )
    ).toBeGreaterThan(10);

    await userEvent.click(canvas.getByTestId("story-next"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().frogMessages.length)
    ).toBeGreaterThan(0);

    // Очистить → активировать: повторная активация обязана снова поднять и
    // хаб, и загрузку призов.
    await userEvent.click(canvas.getByTestId("story-clear"));

    await waitFor(
      () =>
        useFrogPrizesStore.getState().status === "ready" &&
        useFrogPrizesStore.getState().prizes.length > 0
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => useOverlayHubStore.getState().currentFrogMessage)
    ).toBeDefined();
  },
};
