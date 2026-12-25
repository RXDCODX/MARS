import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";

import type { TekkenOverlayDto } from "@/shared/api/tekken";

import {
  TEKKEN_OVERLAY_VARIANTS,
  TekkenOverlayCard,
  type TekkenOverlayVariant,
} from "./TekkenOverlay";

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

const negative: TekkenOverlayDto = {
  ...tracking,
  stats: {
    ...tracking.stats!,
    wins: 5,
    losses: 9,
    pointsBalance: -120,
  },
};

const zero: TekkenOverlayDto = {
  ...tracking,
  stats: {
    ...tracking.stats!,
    wins: 6,
    losses: 6,
    pointsBalance: 0,
  },
};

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

const meta: Meta<typeof TekkenOverlayCard> = {
  title: "OBS Components/Tekken",
  component: TekkenOverlayCard,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Полноэкранная панель статистики Tekken 8 для OBS: победы, поражения, баланс и нижняя полоса баланса. Вариант оформления задаётся параметром `?variant=` (`arena`, `duel`, `bulletin`, `rails`, `neon`), по умолчанию `arena`. В приложении сама опрашивает /api/Tekken/overlay и скрыта, когда слежение не ведётся.",
      },
    },
  },
  argTypes: {
    variant: {
      control: {
        type: "select",
        labels: {
          arena: "Арена",
          duel: "Дуэль",
          bulletin: "Бюллетень",
          rails: "Рейки",
          neon: "Неон",
        },
      },
      options: [...TEKKEN_OVERLAY_VARIANTS],
      description: "Вариант оформления, соответствует параметру `?variant=`",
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

function expectStats(
  canvasElement: HTMLElement,
  expected: {
    variant: TekkenOverlayVariant;
    state: "stats" | "stats-error";
    balance: "positive" | "negative" | "neutral";
    wins: string;
    losses: string;
    balanceText: string;
    barLabel: string;
  }
) {
  const root = canvasElement.querySelector('[data-testid="tekken-overlay"]');

  expect(root).not.toBeNull();
  expect(root?.getAttribute("data-variant")).toBe(expected.variant);
  expect(root?.getAttribute("data-state")).toBe(expected.state);
  expect(root?.getAttribute("data-balance")).toBe(expected.balance);
  expect(
    canvasElement.querySelector('[data-testid="tekken-wins"]')?.textContent
  ).toBe(expected.wins);
  expect(
    canvasElement.querySelector('[data-testid="tekken-losses"]')?.textContent
  ).toBe(expected.losses);
  expect(
    canvasElement.querySelector('[data-testid="tekken-balance"]')?.textContent
  ).toBe(expected.balanceText);

  const bar = canvasElement.querySelector('[data-testid="tekken-balance-bar"]');
  expect(bar).not.toBeNull();
  expect(bar?.getAttribute("data-balance")).toBe(expected.balance);
  expect(bar?.getAttribute("aria-label")).toBe(expected.barLabel);

  expect(canvasElement.textContent).toContain("Победы");
  expect(canvasElement.textContent).toContain("Поражения");
  expect(canvasElement.textContent).toContain("Баланс");
  expect(canvasElement.querySelector("img")).toBeNull();
  expect(canvasElement.textContent).not.toContain("KazuyaMain");
  expect(canvasElement.textContent).not.toContain("Получено");
  expect(canvasElement.textContent).not.toContain("Потеряно");
  expect(canvasElement.textContent).not.toContain("Обновлено");
  if (expected.state === "stats") {
    expect(canvasElement.textContent).not.toContain("Steam");
  }
}

export const Default: Story = {
  args: { data: tracking, variant: "arena" },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      variant: "arena",
      state: "stats",
      balance: "positive",
      wins: "12",
      losses: "4",
      balanceText: "+110",
      barLabel: "Положительный баланс",
    });
  },
};

export const DuelNegative: Story = {
  args: { data: negative, variant: "duel" },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      variant: "duel",
      state: "stats",
      balance: "negative",
      wins: "5",
      losses: "9",
      balanceText: "-120",
      barLabel: "Отрицательный баланс",
    });
  },
};

export const BulletinZero: Story = {
  args: { data: zero, variant: "bulletin" },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      variant: "bulletin",
      state: "stats",
      balance: "neutral",
      wins: "6",
      losses: "6",
      balanceText: "0",
      barLabel: "Нулевой баланс",
    });
  },
};

export const Rails: Story = {
  args: { data: tracking, variant: "rails" },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      variant: "rails",
      state: "stats",
      balance: "positive",
      wins: "12",
      losses: "4",
      balanceText: "+110",
      barLabel: "Положительный баланс",
    });
  },
};

export const Neon: Story = {
  args: { data: tracking, variant: "neon" },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      variant: "neon",
      state: "stats",
      balance: "positive",
      wins: "12",
      losses: "4",
      balanceText: "+110",
      barLabel: "Положительный баланс",
    });
  },
};

export const ErrorWithLastStats: Story = {
  args: {
    data: {
      ...tracking,
      errorMessage: "MARS.Steam не подключён: войдите в Steam в разделе Steam.",
    },
    variant: "arena",
  },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expectStats(canvasElement, {
      variant: "arena",
      state: "stats-error",
      balance: "positive",
      wins: "12",
      losses: "4",
      balanceText: "+110",
      barLabel: "Положительный баланс",
    });
    expect(
      canvasElement.querySelector('[role="alert"]')?.textContent
    ).toContain("MARS.Steam не подключён");
  },
};

export const ErrorOnly: Story = {
  args: { data: errorOnly, variant: "duel" },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    const root = canvasElement.querySelector('[data-testid="tekken-overlay"]');

    expect(root).not.toBeNull();
    expect(root?.getAttribute("data-variant")).toBe("duel");
    expect(root?.getAttribute("data-state")).toBe("error-only");
    expect(root?.getAttribute("data-balance")).toBeNull();
    expect(
      canvasElement.querySelector('[role="alert"]')?.textContent
    ).toContain("MARS.Steam не подключён");
    expect(
      canvasElement.querySelector('[data-testid="tekken-wins"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-losses"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-balance"]')
    ).toBeNull();
    expect(
      canvasElement.querySelector('[data-testid="tekken-balance-bar"]')
    ).toBeNull();
  },
};

export const Hidden: Story = {
  args: { data: hidden, variant: "arena" },
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(
      canvasElement.querySelector('[data-testid="tekken-overlay"]')
    ).toBeNull();
  },
};
