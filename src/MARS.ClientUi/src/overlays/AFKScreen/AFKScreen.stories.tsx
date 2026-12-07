import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";

import AFKScreen from "./AFKScreen";

const meta: Meta<typeof AFKScreen> = {
  title: "OBS Components/AFKScreen",
  component: AFKScreen,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "AFK-экран на YouTube IFrame API. Плейлист зашит в компонент, поэтому стори только монтирует его: внешний сервис в тестах не проверяется.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(canvasElement).toBeInTheDocument();
  },
};
