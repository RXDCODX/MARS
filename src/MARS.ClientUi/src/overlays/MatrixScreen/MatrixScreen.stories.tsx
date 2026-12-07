import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";

import { waitFor } from "@/overlays/__storybook__/waitFor";

import MatrixScreen from "./MatrixScreen";

const meta: Meta<typeof MatrixScreen> = {
  title: "OBS Components/MatrixScreen",
  component: MatrixScreen,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Матрица на внешнем iframe (rezmason.github.io/matrix). Параметры передаются опциями; стори монтирует экран и проверяет, что iframe создан.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <MatrixScreen
      options={{ version: "classic", skipIntro: true, numColumns: 40 }}
    />
  ),
  play: async ({ canvasElement }) => {
    expect(
      await waitFor(() => canvasElement.querySelector("iframe"), {
        timeout: 3000,
      })
    ).toBeTruthy();
  },
};

export const MegaCity: Story = {
  render: () => (
    <MatrixScreen
      options={{ version: "megacity", skipIntro: true, numColumns: 60 }}
    />
  ),
};
