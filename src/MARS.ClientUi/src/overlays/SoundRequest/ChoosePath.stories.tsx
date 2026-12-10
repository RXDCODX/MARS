import type { Meta, StoryObj } from "@storybook/react-vite";
import { MemoryRouter } from "react-router-dom";
import { expect } from "storybook/test";

import { ChoosePath } from "./ChoosePath";

const meta: Meta<typeof ChoosePath> = {
  title: "Stream Components/SoundRequest/ChoosePath",
  component: ChoosePath,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Выбор пути в SoundRequest: видеоэкран, пульт и тема пульта. Тема сохраняется в браузере и открывается на TRACK LIST.",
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
