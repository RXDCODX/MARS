import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";

import { useScoreboardStore } from "./AdminPanel";
import Scoreboard from "./Scoreboard";

/**
 * Табло рисует себя из стора, поэтому каждая стори сначала сбрасывает
 * состояние, а затем выставляет нужные поля. Соединение с хабом табло в стори
 * не поднимается до сервера: `useScoreboardHub` пытается, получает отказ и
 * оставляет значения по умолчанию, что и нужно для визуальной проверки.
 */
const meta: Meta<typeof Scoreboard> = {
  title: "Stream Components/Scoreboard",
  component: Scoreboard,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Табло для OBS: игроки, счета, флаги, заголовок и режим боя. Состояние читается из стора, значения по умолчанию дают заполненный экран.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
  decorators: [
    Story => (
      <div
        style={{
          width: "100vw",
          height: "100vh",
          background: "linear-gradient(135deg, #1e3c72 0%, #2a5298 100%)",
          position: "relative",
          overflow: "hidden",
        }}
      >
        <Story />
      </div>
    ),
  ],
  beforeEach: () => {
    useScoreboardStore.getState().reset();
    useScoreboardStore.setState({ hasReceivedInitialState: true });
  },
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="obs-scoreboard"]')
    ).not.toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="scoreboard-player-1"]')
    ).not.toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="scoreboard-player-2"]')
    ).not.toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="text-player-1-name"]')
        ?.textContent
    ).toContain("RXDCODX");
  },
};

export const TournamentMatch: Story = {
  play: async ({ canvasElement }) => {
    useScoreboardStore.getState().setMeta({ title: "EVO 2026" });

    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="text-tournament-title"]')
        ?.textContent
    ).toContain("EVO 2026");
  },
};

export const FightMode: Story = {
  play: async ({ canvasElement }) => {
    useScoreboardStore.getState().setMeta({ fightRule: "FT3" });

    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="text-fight-mode"]')
        ?.textContent
    ).toContain("FT3");
  },
};

export const WithFlags: Story = {
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    const flag = canvasElement.querySelector(
      '[data-testid="img-player-1-flag"]'
    );

    expect(flag?.getAttribute("src")).toContain("flags/ru.svg");
  },
};

export const Hidden: Story = {
  play: async ({ canvasElement }) => {
    useScoreboardStore.getState().setVisibility(false);

    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="obs-scoreboard"]')
    ).toBeNull();
  },
};
