import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import HighliteMessage from "./HighliteMessage";

const variants = [
  [
    {
      id: "highlite-1",
      color: "#FF7F50",
      message: {
        id: "highlite-1",
        userId: "1001",
        userName: "viewer",
        displayName: "Viewer",
        message: "Это подсвеченное сообщение чата",
        chatColor: "#FF7F50",
        isModerator: false,
        isVip: false,
        isBroadcaster: false,
      },
    },
  ],
  [
    {
      id: "highlite-2",
      color: "#845ef7",
      message: {
        id: "highlite-2",
        userId: "1002",
        userName: "moderator",
        displayName: "Moderator",
        message:
          "Длинное подсвеченное сообщение, которое проверяет перенос текста в бабле и подпись под ником",
        chatColor: "#845ef7",
        isModerator: true,
        isVip: false,
        isBroadcaster: false,
      },
    },
  ],
  [
    {
      id: "highlite-3",
      color: "#51cf66",
      message: "Старый строковый формат без ника",
    },
  ],
];

const meta: Meta<typeof HighliteMessage> = {
  title: "OBS Components/HighliteMessage",
  component: HighliteMessage,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Подсвеченное сообщение с локальным лицом из бандла. Событие `Highlite` выдаётся кнопкой — так его присылает MARS.Alerts на `IsHighlighted`.",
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
      event="Highlite"
      variants={variants}
      label="Highlite"
    >
      <HighliteMessage />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() =>
        canvasElement.querySelector('[data-testid="highlite-message-content"]')
      )
    ).not.toBeNull();
  },
};
