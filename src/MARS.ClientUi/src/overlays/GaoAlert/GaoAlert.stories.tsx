import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { gaoAlert, storyUsers } from "@/overlays/__storybook__/wire";

import GaoAlertController from "./GaoAlertController";

const variants = [
  [gaoAlert({ isJustText: true, justText: "ГАО!" })],
  [
    gaoAlert({
      id: "gao-2",
      isJustText: false,
      twitchUser: {
        viewCount: 0,
        createdAt: "2026-01-01T00:00:00.000Z",
        displayName: storyUsers.normal.displayName,
        profileImageUrl: storyUsers.normal.profileImageUrl,
      },
    }),
  ],
];

const meta: Meta<typeof GaoAlertController> = {
  title: "OBS Components/GaoAlert",
  component: GaoAlertController,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Гао-алерт: текст или картинка с голосом. Событие `GaoAlert` выдаётся кнопкой.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="GaoAlert" variants={variants} label="GaoAlert">
      <GaoAlertController />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    // Аудио в headless-браузере не играет: компонент сразу завершает алерт по
    // ошибке автовоспроизведения. Проверяем, что сценарий активации смонтировал
    // оверлей и не упал, а не что плашка висит все 5 секунд.
    expect(canvas.getByTestId("obs-gao-alert")).toBeInTheDocument();
  },
};
