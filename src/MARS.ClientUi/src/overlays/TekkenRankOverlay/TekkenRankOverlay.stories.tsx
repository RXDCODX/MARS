import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";

import type { TekkenOverlayDto } from "@/shared/api/tekken";

import { TekkenRankOverlayCard } from "./TekkenRankOverlay";

function rankData(
  overrides: Partial<{
    rank: number;
    rankName: string;
    points: number;
    charaId: string;
    charaName: string;
    errorMessage: string | null;
    isTracking: boolean;
    target: TekkenOverlayDto["target"];
    stats: TekkenOverlayDto["stats"];
  }> = {}
): TekkenOverlayDto {
  const rank = overrides.rank ?? 34;
  const rankName = overrides.rankName ?? "God of Destruction V";
  const points = overrides.points ?? 356_305;

  return {
    isTracking: overrides.isTracking ?? true,
    target:
      overrides.target !== undefined
        ? overrides.target
        : {
            tekkenId: "3S0-0001",
            displayTekkenId: "3S0-0001",
            playerName: "KazuyaMain",
            platform: 1,
            platformLabel: "Steam",
            avatarUrl: null,
            mainCharaId: overrides.charaId ?? "chr_0029",
            mainCharaName: overrides.charaName ?? "Leroy Smith",
            mainCharaRank: rank,
            mainCharaRankName: rankName,
            mainCharaRankPoint: points,
          },
    stats:
      overrides.stats !== undefined
        ? overrides.stats
        : {
            wins: 12,
            losses: 4,
            pointsGained: 150,
            pointsLost: 40,
            pointsBalance: 110,
            currentRank: rank,
            currentRankName: rankName,
            currentRankPoint: points,
          },
    errorMessage: overrides.errorMessage ?? null,
    lastSuccessAtUtc: "2026-01-01T12:34:56Z",
  };
}

const godOfDestructionV = rankData();

const tekkenGodSupreme = rankData({
  rank: 28,
  rankName: "Tekken God Supreme",
  points: 245_000,
  charaId: "chr_0006",
  charaName: "Jin Kazama",
});

const maxRank = rankData({
  rank: 37,
  rankName: "God of Destruction ∞",
  points: 512_345,
  charaId: "chr_0008",
  charaName: "Kazuya Mishima",
});

const belowTgs = rankData({
  rank: 27,
  rankName: "Tekken God",
  points: 1_200,
  charaId: "chr_0008",
  charaName: "Kazuya Mishima",
});

const errorWithData = rankData({
  errorMessage: "MARS.Steam не подключён: войдите в Steam в разделе Steam.",
});

const errorOnly: TekkenOverlayDto = {
  isTracking: false,
  target: null,
  stats: null,
  errorMessage:
    "MARS.Steam не подключён: войдите в Steam в разделе Steam. Длинный текст ошибки переносится и не выходит за пределы компактного уведомления.",
  lastSuccessAtUtc: null,
};

const hidden: TekkenOverlayDto = {
  isTracking: false,
  target: null,
  stats: null,
  errorMessage: null,
  lastSuccessAtUtc: null,
};

const meta: Meta<typeof TekkenRankOverlayCard> = {
  title: "OBS Components/Tekken Rank Overlay",
  component: TekkenRankOverlayCard,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Оверлей прогресса ранга Tekken 8 для OBS: тёмная скошенная плашка очков, полоса прогресса внутри текущего ранга, ранги по сторонам и официальная иконка персонажа по центру. Фон прозрачный, блок центрируется и масштабируется в container units; в приложении опрашивает /api/Tekken/overlay раз в 10 секунд.",
      },
    },
  },
  decorators: [
    Story => (
      <div
        style={{
          width: "100vw",
          height: "100vh",
          position: "relative",
          overflow: "hidden",
          background:
            "radial-gradient(circle at 20% 20%, #123047 0%, #07111d 42%, #030712 100%)",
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

function text(canvasElement: HTMLElement, testId: string): string | null {
  return (
    canvasElement.querySelector(`[data-testid="${testId}"]`)?.textContent ??
    null
  );
}

function attr(
  canvasElement: HTMLElement,
  testId: string,
  name: string
): string | null {
  return (
    canvasElement
      .querySelector(`[data-testid="${testId}"]`)
      ?.getAttribute(name) ?? null
  );
}

export const Default: Story = {
  args: { data: godOfDestructionV },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    const root = canvasElement.querySelector(
      '[data-testid="tekken-rank-overlay"]'
    );
    expect(root).not.toBeNull();
    expect(root?.getAttribute("data-state")).toBe("rank");
    expect(root?.getAttribute("data-rank-mode")).toBe("progress");
    expect(text(canvasElement, "tekken-rank-points")).toBe("356 305");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe(
      "God of Destruction V"
    );
    expect(text(canvasElement, "tekken-rank-current-bound")).toBe("374 999");
    expect(text(canvasElement, "tekken-rank-next-name")).toBe(
      "God of Destruction VI"
    );
    expect(text(canvasElement, "tekken-rank-next-bound")).toBe("399 999");
    expect(attr(canvasElement, "tekken-rank-current-icon", "src")).toContain(
      "hakaishin05"
    );
    expect(attr(canvasElement, "tekken-rank-next-icon", "src")).toContain(
      "hakaishin06"
    );
    expect(attr(canvasElement, "tekken-rank-character-icon", "src")).toContain(
      "jly"
    );
    const marker = canvasElement.querySelector(
      '[data-testid="tekken-rank-marker"]'
    ) as HTMLElement | null;
    expect(marker).not.toBeNull();
    expect(Number.parseFloat(marker?.style.left ?? "")).toBeCloseTo(
      (1305 / 19_999) * 100,
      5
    );
  },
};

export const TekkenGodSupreme: Story = {
  args: { data: tekkenGodSupreme },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(text(canvasElement, "tekken-rank-points")).toBe("245 000");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe(
      "Tekken God Supreme"
    );
    expect(text(canvasElement, "tekken-rank-current-bound")).toBe("252 999");
    expect(text(canvasElement, "tekken-rank-next-name")).toBe(
      "God of Destruction"
    );
    expect(text(canvasElement, "tekken-rank-next-bound")).toBe("274 999");
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-bar"]')
    ).not.toBeNull();
  },
};

export const MaxRank: Story = {
  args: { data: maxRank },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement
        .querySelector('[data-testid="tekken-rank-overlay"]')
        ?.getAttribute("data-rank-mode")
    ).toBe("max");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe(
      "God of Destruction ∞"
    );
    expect(text(canvasElement, "tekken-rank-max")).toContain(
      "Максимальный ранг"
    );
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-next"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-current-bound"]')
    ).toBeNull();
    const fill = canvasElement.querySelector(
      '[data-testid="tekken-rank-progress"]'
    ) as HTMLElement | null;
    const marker = canvasElement.querySelector(
      '[data-testid="tekken-rank-marker"]'
    ) as HTMLElement | null;
    expect(Number.parseFloat(fill?.style.width ?? "")).toBe(100);
    expect(Number.parseFloat(marker?.style.left ?? "")).toBe(100);
  },
};

export const BelowTgs: Story = {
  args: { data: belowTgs },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement
        .querySelector('[data-testid="tekken-rank-overlay"]')
        ?.getAttribute("data-rank-mode")
    ).toBe("below-tgs");
    expect(text(canvasElement, "tekken-rank-points")).toBe("1 200");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe("Tekken God");
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-bar"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-next"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-current-bound"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-max"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-character-icon"]')
    ).not.toBeNull();
  },
};

export const ErrorWithLastData: Story = {
  args: { data: errorWithData },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement
        .querySelector('[data-testid="tekken-rank-overlay"]')
        ?.getAttribute("data-state")
    ).toBe("rank-error");
    expect(text(canvasElement, "tekken-rank-points")).toBe("356 305");
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-bar"]')
    ).not.toBeNull();
    expect(
      canvasElement.querySelector('[role="alert"]')?.textContent
    ).toContain("MARS.Steam не подключён");
  },
};

export const ErrorOnly: Story = {
  args: { data: errorOnly },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    const root = canvasElement.querySelector(
      '[data-testid="tekken-rank-overlay"]'
    );
    expect(root?.getAttribute("data-state")).toBe("error-only");
    expect(root?.getAttribute("data-rank-mode")).toBeNull();
    expect(
      canvasElement.querySelector('[role="alert"]')?.textContent
    ).toContain("MARS.Steam не подключён");
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-points"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-bar"]')
    ).toBeNull();
  },
};

export const Hidden: Story = {
  args: { data: hidden },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-overlay"]')
    ).toBeNull();
  },
};
