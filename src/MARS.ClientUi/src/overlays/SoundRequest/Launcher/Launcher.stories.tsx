import type { Meta, StoryObj } from "@storybook/react-vite";
import { MemoryRouter } from "react-router-dom";
import { expect } from "storybook/test";

import { SoundRequestLauncher } from "./Launcher";

const meta: Meta<typeof SoundRequestLauncher> = {
  title: "Stream Components/SoundRequest/Launcher",
  component: SoundRequestLauncher,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Выбор того, что открывать: оверлей в OBS, пульт стримера и тема пульта.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
  decorators: [
    Story => (
      <MemoryRouter initialEntries={["/sr"]}>
        <div
          data-testid="choose-path-frame"
          style={{ width: "1280px", height: "720px", overflow: "hidden" }}
        >
          <Story />
        </div>
      </MemoryRouter>
    ),
  ],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  args: {},
  play: async ({ canvasElement }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();
  },
};
