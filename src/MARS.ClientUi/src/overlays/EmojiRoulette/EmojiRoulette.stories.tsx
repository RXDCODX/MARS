import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";
import { storyUsers } from "@/overlays/__storybook__/wire";

import EmojiRoulette from "./EmojiRouletteManager";

const storySlots = {
  kappa: {
    provider: "twitch",
    scope: "global",
    emoteId: "25",
    name: "Kappa",
  },
  okayeg: {
    provider: "7tv",
    scope: "channel",
    emoteId: "01EZPFKAH8000FNWX000ADZW5H",
    name: "Okayeg",
  },
  lul: {
    provider: "bttv",
    scope: "global",
    emoteId: "567b00c61ddbe1786688a633",
    name: "LuL",
  },
  yoohoo: {
    provider: "ffz",
    scope: "global",
    emoteId: "6",
    name: "YooHoo",
  },
} as const;

const variants = [
  [
    {
      user: storyUsers.normal,
      slots: [storySlots.okayeg, storySlots.lul, storySlots.yoohoo],
      outcome: "Miss",
      refundedPoints: 0,
      refundedRedemptions: 0,
    },
  ],
  [
    {
      user: storyUsers.moderator,
      slots: [storySlots.lul, storySlots.lul, storySlots.lul],
      outcome: "SameEmoji",
      refundedPoints: 8,
      refundedRedemptions: 1,
    },
  ],
  [
    {
      user: storyUsers.broadcaster,
      slots: [storySlots.kappa, storySlots.kappa, storySlots.kappa],
      outcome: "Jackpot",
      refundedPoints: 320,
      refundedRedemptions: 3,
    },
  ],
];

/** Карточка награды канала: что покупает зритель за 8 баллов. */
function RewardCard() {
  return (
    <div
      data-testid="reward-card"
      style={{
        position: "fixed",
        left: 16,
        bottom: 16,
        zIndex: 10_000,
        display: "flex",
        flexDirection: "column",
        gap: 6,
        maxWidth: 420,
        padding: "14px 18px",
        borderRadius: 14,
        border: "1px solid rgba(255,255,255,0.18)",
        background: "rgba(12,12,20,0.85)",
        color: "#fff",
        fontFamily: "system-ui, sans-serif",
        boxShadow: "0 0 24px rgba(0,0,0,0.5)",
      }}
    >
      <div
        style={{
          display: "flex",
          alignItems: "baseline",
          justifyContent: "space-between",
          gap: 12,
        }}
      >
        <strong style={{ fontSize: 18 }}>🎰 Эмодзи-рулетка</strong>
        <span style={{ color: "#f700ff", fontWeight: 700 }}>8 баллов</span>
      </div>
    </div>
  );
}

const meta: Meta<typeof EmojiRoulette> = {
  title: "OBS Components/EmojiRoulette",
  component: EmojiRoulette,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Эмодзи-рулетка за 8 баллов канала: три барабана, итог и возвраты. Событие `EmojiRoulette` выдаётся кнопкой, варианты переключаются «Следующий».",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => (
    <>
      <RewardCard />
      <OverlayStoryStage
        event="EmojiRoulette"
        variants={variants}
        label="EmojiRoulette"
      >
        <EmojiRoulette />
      </OverlayStoryStage>
    </>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    await userEvent.click(canvas.getByTestId("story-activate"));

    await waitFor(() =>
      canvasElement.textContent?.includes(storyUsers.normal.displayName)
    );

    expect(canvasElement.textContent).toContain(storyUsers.normal.displayName);

    const rewardCard = within(canvas.getByTestId("reward-card"));
    expect(rewardCard.getByText("🎰 Эмодзи-рулетка")).toBeTruthy();
    expect(rewardCard.getByText("8 баллов")).toBeTruthy();

    // Правила награды живут в описании Twitch-награды, а не в стори или оверлее.
    const content = canvasElement.textContent ?? "";
    expect(content).not.toContain("3 одинаковых");
    expect(content).not.toContain("3 каппы");
    expect(content).not.toContain("возврат активации");
  },
};
