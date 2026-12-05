import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const rewardsData = vi.hoisted(() => ({
  rewards: [] as Array<Record<string, unknown>>,
}));

vi.mock("@/shared/api/http-clients/ChannelRewardsManager", () => ({
  ChannelRewardsManager: class {
    channelRewardsManagerLocalList = async () => ({
      data: { result: rewardsData.rewards },
    });
    channelRewardsManagerLocalUpdate = vi.fn();
    channelRewardsManagerSyncCreate = vi.fn();
  },
}));

import TwitchRewardsPage from "./TwitchRewardsPage";

const renderPage = () =>
  render(
    <Providers>
      <TwitchRewardsPage />
    </Providers>
  );

const reward = {
  id: "reward-1",
  title: "Тестовая награда",
  prompt: "Описание награды",
  cost: 100,
  isEnabled: true,
  isUserInputRequired: false,
  isMaxPerStreamEnabled: false,
  isMaxPerUserPerStreamEnabled: false,
  isGlobalCooldownEnabled: false,
  shouldRedemptionsSkipRequestQueue: false,
  isDeleted: false,
  backgroundColor: "#ff0000",
  twitchRewardId: "tw-1",
};

describe("TwitchRewardsPage", () => {
  beforeEach(() => {
    rewardsData.rewards = [];
  });

  it("renders the page heading and empty state", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", { name: "Твич награды", level: 1 })
    ).toBeTruthy();
    expect(screen.getByText("Награды не найдены")).toBeTruthy();
  });

  it("renders a loaded reward", async () => {
    rewardsData.rewards = [reward];

    renderPage();

    expect(await screen.findByText("Тестовая награда")).toBeTruthy();
    expect(screen.getByText("Описание награды")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Сохранить Тестовая награда" })
    ).toBeTruthy();
  });
});
