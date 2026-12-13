import { describe, expect, it } from "vitest";

import type { ChannelRewardRecord } from "@/shared/api";

import {
  filterRewards,
  hasUnsavedChanges,
  readRewardsPayload,
  sortRewards,
  summarizeRewards,
  toUpdateDto,
} from "./rewardsState";

const reward = (
  overrides: Partial<ChannelRewardRecord> = {}
): ChannelRewardRecord => ({
  id: "reward-1",
  title: "Награда",
  prompt: "Промпт",
  cost: 100,
  isEnabled: true,
  isUserInputRequired: false,
  isMaxPerStreamEnabled: false,
  isMaxPerUserPerStreamEnabled: false,
  isGlobalCooldownEnabled: false,
  shouldRedemptionsSkipRequestQueue: false,
  isDeleted: false,
  twitchRewardId: "tw-1",
  ...overrides,
});

describe("filterRewards", () => {
  const rewards = [
    reward({ id: "1", title: "Яблочный сок", prompt: "Сок" }),
    reward({ id: "2", title: "Груша", prompt: "Фрукт", isEnabled: false }),
  ];

  it("matches title and prompt case-insensitively", () => {
    expect(filterRewards(rewards, "сок", "all").map(item => item.id)).toEqual([
      "1",
    ]);
    expect(filterRewards(rewards, "фрукт", "all").map(item => item.id)).toEqual(
      ["2"]
    );
  });

  it("filters by status together with the query", () => {
    expect(filterRewards(rewards, "", "enabled").map(item => item.id)).toEqual([
      "1",
    ]);
    expect(filterRewards(rewards, "", "disabled").map(item => item.id)).toEqual(
      ["2"]
    );
    expect(filterRewards(rewards, "груша", "enabled")).toEqual([]);
  });
});

describe("sortRewards", () => {
  const rewards = [
    reward({ id: "a", title: "Бета", cost: 50 }),
    reward({ id: "b", title: "Альфа", cost: 300 }),
    reward({ id: "c", title: "Гамма", cost: 300 }),
  ];

  it("keeps the Twitch order for the source sort", () => {
    expect(sortRewards(rewards, "source").map(item => item.id)).toEqual([
      "a",
      "b",
      "c",
    ]);
  });

  it("sorts by title", () => {
    expect(sortRewards(rewards, "title").map(item => item.id)).toEqual([
      "b",
      "a",
      "c",
    ]);
  });

  it("sorts by cost and breaks ties by title", () => {
    expect(sortRewards(rewards, "cost-asc").map(item => item.id)).toEqual([
      "a",
      "b",
      "c",
    ]);
    expect(sortRewards(rewards, "cost-desc").map(item => item.id)).toEqual([
      "b",
      "c",
      "a",
    ]);
  });

  it("does not mutate the input", () => {
    const source = [rewards[2], rewards[0]];
    const before = source.map(item => item.id);

    sortRewards(source, "title");

    expect(source.map(item => item.id)).toEqual(before);
  });
});

describe("summarizeRewards", () => {
  it("counts enabled and disabled rewards", () => {
    expect(
      summarizeRewards([
        reward({ id: "1" }),
        reward({ id: "2", isEnabled: false }),
        reward({ id: "3" }),
      ])
    ).toEqual({ total: 3, enabled: 2, disabled: 1 });
  });
});

describe("drafts", () => {
  it("detects only real changes", () => {
    const base = reward();

    expect(hasUnsavedChanges(base, {})).toBe(false);
    expect(hasUnsavedChanges(base, { isEnabled: true })).toBe(false);
    expect(hasUnsavedChanges(base, { isEnabled: false })).toBe(true);
  });

  it("drops limit numbers while the limit is disabled", () => {
    const base = reward({
      isMaxPerStreamEnabled: true,
      maxPerStream: 5,
      isMaxPerUserPerStreamEnabled: true,
      maxPerUserPerStream: 2,
      isGlobalCooldownEnabled: true,
      globalCooldownSeconds: 30,
    });

    expect(toUpdateDto(base, { isMaxPerStreamEnabled: false })).toMatchObject({
      isMaxPerStreamEnabled: false,
      maxPerStream: undefined,
      maxPerUserPerStream: 2,
      globalCooldownSeconds: 30,
    });

    expect(
      toUpdateDto(base, {
        isGlobalCooldownEnabled: false,
        isMaxPerUserPerStreamEnabled: false,
      })
    ).toMatchObject({
      maxPerUserPerStream: undefined,
      globalCooldownSeconds: undefined,
    });
  });
});

describe("readRewardsPayload", () => {
  it("reads the payload from result and data", () => {
    const list = [reward()];

    expect(readRewardsPayload({ success: true, result: list })).toHaveLength(1);
    expect(readRewardsPayload({ success: true, data: list })).toHaveLength(1);
  });

  it("drops deleted rewards", () => {
    expect(
      readRewardsPayload({
        success: true,
        result: [reward(), reward({ id: "2", isDeleted: true })],
      }).map(item => item.id)
    ).toEqual(["reward-1"]);
  });

  it("throws on a contract mismatch instead of returning an empty list", () => {
    expect(() =>
      readRewardsPayload({ success: true, result: undefined })
    ).toThrow("Не удалось загрузить награды");
    expect(() => readRewardsPayload(undefined)).toThrow(
      "Не удалось загрузить награды"
    );
  });
});
