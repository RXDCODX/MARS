import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";

import type { TekkenOverlayDto } from "@/shared/api/tekken";

import { TekkenOverlayCard } from "./TekkenOverlay";

const tracking: TekkenOverlayDto = {
  isTracking: true,
  target: {
    tekkenId: "3S0-0001",
    displayTekkenId: "3S0-0001",
    playerName: "KazuyaMain",
    platform: 1,
    platformLabel: "Steam",
    avatarUrl: "https://example.test/kazuya.png",
    mainCharaId: "1",
    mainCharaName: "Kazuya Mishima",
    mainCharaRank: 25,
    mainCharaRankName: "Tekken God",
    mainCharaRankPoint: 1200,
  },
  stats: {
    wins: 12,
    losses: 4,
    pointsGained: 150,
    pointsLost: 40,
    pointsBalance: 110,
    currentRank: 25,
    currentRankName: "Tekken God",
    currentRankPoint: 1200,
  },
  errorMessage: null,
  lastSuccessAtUtc: "2026-01-01T12:34:56Z",
};

const meta: Meta<typeof TekkenOverlayCard> = {
  title: "OBS Components/Tekken",
  component: TekkenOverlayCard,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Компактная карточка статистики Tekken 8 для угла экрана OBS. В приложении сама опрашивает /api/Tekken/overlay и скрыта, когда слежение не ведётся.",
      },
    },
  },
  decorators: [
    Story => (
      <div
        style={{
          width: "100vw",
          height: "100vh",
          background: "linear-gradient(135deg, #1e293b 0%, #0f172a 100%)",
          position: "relative",
          overflow: "hidden",
        }}
      >
        <Story />
      </div>
    ),
  ],
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  args: { data: tracking },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="tekken-overlay"]')
    ).not.toBeNull();
    expect(canvasElement.textContent).toContain("Победы");
    expect(canvasElement.textContent).toContain("+150");
    expect(canvasElement.textContent).toContain("-40");
  },
};

export const ErrorWithLastStats: Story = {
  args: {
    data: {
      ...tracking,
      errorMessage: "MARS.Steam не подключён: войдите в Steam в разделе Steam.",
    },
  },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(canvasElement.textContent).toContain("KazuyaMain");
    expect(canvasElement.textContent).toContain("MARS.Steam не подключён");
  },
};

export const ConsoleFallback: Story = {
  args: {
    data: {
      ...tracking,
      target: {
        ...tracking.target!,
        avatarUrl: null,
        platform: 2,
        platformLabel: "PlayStation 5",
      },
    },
  },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(canvasElement.textContent).toContain("PlayStation 5");
    expect(canvasElement.querySelector("img")).toBeNull();
  },
};

export const Hidden: Story = {
  args: {
    data: {
      isTracking: false,
      target: null,
      stats: null,
      errorMessage: null,
      lastSuccessAtUtc: null,
    },
  },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="tekken-overlay"]')
    ).toBeNull();
  },
};
