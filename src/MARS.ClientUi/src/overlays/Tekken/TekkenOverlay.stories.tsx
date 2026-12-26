import type { Decorator, Meta, StoryObj } from "@storybook/react-vite";
import type { CSSProperties } from "react";
import { expect } from "storybook/test";

import type { TekkenOverlayDto } from "@/shared/api/tekken";

import { TekkenOverlayCard } from "./TekkenOverlay";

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

const statsMissing = rankData({
  stats: null,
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

const checkerboardStyle: CSSProperties = {
  backgroundColor: "#1f2937",
  backgroundImage:
    "linear-gradient(45deg, #4b5563 25%, transparent 25%, transparent 75%, #4b5563 75%), linear-gradient(45deg, #4b5563 25%, transparent 25%, transparent 75%, #4b5563 75%)",
  backgroundPosition: "0 0, 20px 20px",
  backgroundSize: "40px 40px",
};

function frame(style: CSSProperties): Decorator {
  return Story => (
    <div
      style={{
        width: "100vw",
        height: "100vh",
        position: "relative",
        overflow: "hidden",
        ...style,
      }}
    >
      <Story />
    </div>
  );
}

const gameGradientDecorator = frame({
  background:
    "radial-gradient(circle at 20% 20%, #123047 0%, #07111d 42%, #030712 100%)",
});

const narrowPortraitDecorator: Decorator = Story => (
  <div
    style={{
      ...checkerboardStyle,
      width: 360,
      height: 800,
      position: "relative",
      overflow: "hidden",
      transform: "translateZ(0)",
    }}
  >
    <Story />
  </div>
);

const meta: Meta<typeof TekkenOverlayCard> = {
  title: "OBS Components/Tekken Overlay",
  component: TekkenOverlayCard,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Объединённый оверлей Tekken 8 для OBS: прозрачный фон, сверху статистика матчей (победы, винрейт, поражения, заработанные и потерянные очки), ниже ранг, полоса прогресса и иконка персонажа. Масштабируется через container units; в приложении опрашивает /api/Tekken/overlay раз в 10 секунд.",
      },
    },
  },
  decorators: [frame(checkerboardStyle)],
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

function expectStats(
  canvasElement: HTMLElement,
  expected: {
    wins: string;
    winrate: string;
    losses: string;
    gained: string;
    lost: string;
  }
) {
  expect(text(canvasElement, "tekken-wins")).toBe(expected.wins);
  expect(text(canvasElement, "tekken-winrate")).toBe(expected.winrate);
  expect(text(canvasElement, "tekken-losses")).toBe(expected.losses);
  expect(text(canvasElement, "tekken-points-gained")).toBe(expected.gained);
  expect(text(canvasElement, "tekken-points-lost")).toBe(expected.lost);

  expect(
    canvasElement.querySelector('[data-testid="tekken-balance"]')
  ).toBeNull();
  expect(
    canvasElement.querySelector('[data-testid="tekken-balance-bar"]')
  ).toBeNull();
  expect(canvasElement.textContent).not.toContain("Баланс");
}

export const Default: Story = {
  args: { data: godOfDestructionV },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    const root = canvasElement.querySelector(
      '[data-testid="tekken-overlay"]'
    ) as HTMLElement | null;
    expect(root).not.toBeNull();
    expect(root?.getAttribute("data-state")).toBe("rank");
    expect(root?.getAttribute("data-rank-mode")).toBe("progress");
    expect(getComputedStyle(root!).backgroundColor).toBe("rgba(0, 0, 0, 0)");

    expectStats(canvasElement, {
      wins: "12",
      winrate: "75%",
      losses: "4",
      gained: "+150",
      lost: "−40",
    });

    expect(text(canvasElement, "tekken-rank-points")).toBe("356 305");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe(
      "God of Destruction V"
    );
    expect(text(canvasElement, "tekken-rank-current-bound")).toBe("355 000");
    expect(text(canvasElement, "tekken-rank-next-name")).toBe(
      "God of Destruction VI"
    );
    expect(text(canvasElement, "tekken-rank-next-bound")).toBe("375 000");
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

export const OnGameGradient: Story = {
  args: { data: godOfDestructionV },
  decorators: [gameGradientDecorator],
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="tekken-overlay"]')
    ).not.toBeNull();
    expectStats(canvasElement, {
      wins: "12",
      winrate: "75%",
      losses: "4",
      gained: "+150",
      lost: "−40",
    });
    expect(text(canvasElement, "tekken-rank-points")).toBe("356 305");
  },
};

export const TekkenGodSupreme: Story = {
  args: { data: tekkenGodSupreme },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      wins: "12",
      winrate: "75%",
      losses: "4",
      gained: "+150",
      lost: "−40",
    });
    expect(text(canvasElement, "tekken-rank-points")).toBe("245 000");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe(
      "Tekken God Supreme"
    );
    expect(text(canvasElement, "tekken-rank-current-bound")).toBe("237 000");
    expect(text(canvasElement, "tekken-rank-next-name")).toBe(
      "God of Destruction"
    );
    expect(text(canvasElement, "tekken-rank-next-bound")).toBe("253 000");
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
        .querySelector('[data-testid="tekken-overlay"]')
        ?.getAttribute("data-rank-mode")
    ).toBe("max");
    expectStats(canvasElement, {
      wins: "12",
      winrate: "75%",
      losses: "4",
      gained: "+150",
      lost: "−40",
    });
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
        .querySelector('[data-testid="tekken-overlay"]')
        ?.getAttribute("data-rank-mode")
    ).toBe("below-tgs");
    expectStats(canvasElement, {
      wins: "12",
      winrate: "75%",
      losses: "4",
      gained: "+150",
      lost: "−40",
    });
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

export const StatsMissing: Story = {
  args: { data: statsMissing },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      wins: "—",
      winrate: "—",
      losses: "—",
      gained: "—",
      lost: "—",
    });
    expect(text(canvasElement, "tekken-rank-points")).toBe("356 305");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe(
      "God of Destruction V"
    );
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-bar"]')
    ).not.toBeNull();
    expect(canvasElement.querySelector('[role="alert"]')).toBeNull();
  },
};

export const ErrorWithLastData: Story = {
  args: { data: errorWithData },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement
        .querySelector('[data-testid="tekken-overlay"]')
        ?.getAttribute("data-state")
    ).toBe("rank-error");
    expectStats(canvasElement, {
      wins: "12",
      winrate: "75%",
      losses: "4",
      gained: "+150",
      lost: "−40",
    });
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

    const root = canvasElement.querySelector('[data-testid="tekken-overlay"]');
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
    expect(
      canvasElement.querySelector('[data-testid="tekken-stats"]')
    ).toBeNull();
  },
};

export const Hidden: Story = {
  args: { data: hidden },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="tekken-overlay"]')
    ).toBeNull();
  },
};

export const NarrowPortrait: Story = {
  args: { data: godOfDestructionV },
  decorators: [narrowPortraitDecorator],
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      wins: "12",
      winrate: "75%",
      losses: "4",
      gained: "+150",
      lost: "−40",
    });
    expect(text(canvasElement, "tekken-rank-points")).toBe("356 305");
    expect(text(canvasElement, "tekken-rank-current-name")).toBe(
      "God of Destruction V"
    );
    expect(
      canvasElement.querySelector('[data-testid="tekken-rank-next"]')
    ).not.toBeNull();

    const overlay = canvasElement.querySelector(
      '[data-testid="tekken-overlay"]'
    ) as HTMLElement;
    const card = overlay.firstElementChild as HTMLElement;
    const overlayRect = overlay.getBoundingClientRect();
    const cardRect = card.getBoundingClientRect();

    expect(Math.round(overlayRect.width)).toBe(360);
    expect(Math.round(overlayRect.height)).toBe(800);
    expect(cardRect.left).toBeGreaterThanOrEqual(overlayRect.left);
    expect(cardRect.right).toBeLessThanOrEqual(overlayRect.right);
    expect(cardRect.top).toBeGreaterThanOrEqual(overlayRect.top);
    expect(cardRect.bottom).toBeLessThanOrEqual(overlayRect.bottom);

    const stats = canvasElement.querySelector(
      '[data-testid="tekken-stats"]'
    ) as HTMLElement;
    const rows = [...stats.querySelectorAll("dl")];
    const plates = [...stats.querySelectorAll("dl > div")];
    const labels = [...stats.querySelectorAll("dt")];
    const values = [...stats.querySelectorAll("dd")];

    expect(rows).toHaveLength(2);
    expect(plates).toHaveLength(5);
    expect(labels.map(label => label.textContent)).toEqual([
      "ПОБЕДЫ",
      "ВИНРЕЙТ",
      "ПОРАЖЕНИЯ",
      "ЗАРАБОТАНО",
      "ПОТЕРЯНО",
    ]);
    expect(values.map(value => value.textContent)).toEqual([
      "12",
      "75%",
      "4",
      "+150",
      "−40",
    ]);

    for (const element of [...plates, ...labels, ...values]) {
      expect(element.clientWidth).toBeGreaterThan(0);
      expect(element.scrollWidth).toBeLessThanOrEqual(element.clientWidth + 1);
    }

    for (const plate of plates) {
      const plateRect = plate.getBoundingClientRect();
      const children = [...plate.querySelectorAll("dt, dd")];

      expect(plateRect.left).toBeGreaterThanOrEqual(overlayRect.left);
      expect(plateRect.right).toBeLessThanOrEqual(overlayRect.right);

      for (const child of children) {
        const childRect = child.getBoundingClientRect();

        expect(childRect.left).toBeGreaterThanOrEqual(plateRect.left - 2);
        expect(childRect.right).toBeLessThanOrEqual(plateRect.right + 2);
        expect(childRect.top).toBeGreaterThanOrEqual(plateRect.top - 2);
        expect(childRect.bottom).toBeLessThanOrEqual(plateRect.bottom + 2);
      }
    }
  },
};
