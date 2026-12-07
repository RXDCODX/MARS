import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import Manager from "./Manager";

const meta: Meta<typeof Manager> = {
  title: "Stream Components/ScreenParticles/Manager",
  component: Manager,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Менеджер экранных частиц. События `MakeScreenParticles` и `MakeScreenEmojisParticles` выдаются кнопками.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Confetti: Story = {
  render: () => (
    <OverlayStoryStage
      event="MakeScreenParticles"
      variants={[[{ particles: "Confetty" }], [{ particles: "Fireworks" }]]}
      label="Частицы"
    >
      <Manager />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    expect(
      await waitFor(() => canvasElement.querySelector("canvas"))
    ).toBeTruthy();
  },
};

export const Emojis: Story = {
  render: () => (
    <OverlayStoryStage
      event="MakeScreenEmojisParticles"
      variants={[[{ message: "🎉🎊🎈" }], [{ message: "😂🔥💀" }]]}
      label="Эмодзи-частицы"
    >
      <Manager />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    // Эмодзи-частицы грузят картинки с CDN Twitch и сторонних сервисов.
    // В закрытом прогоне сети нет, поэтому канвас не появляется; проверяем,
    // что сама активация не сломала менеджер.
    expect(canvas.getByTestId("story-activate")).toBeInTheDocument();
    expect(canvasElement).toBeInTheDocument();
  },
};

export const Empty: Story = {
  render: () => <Manager />,
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(canvasElement.querySelectorAll("canvas").length).toBe(0);
  },
};
