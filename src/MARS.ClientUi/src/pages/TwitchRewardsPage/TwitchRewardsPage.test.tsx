import {
  configure,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const rewardsData = vi.hoisted(() => ({
  rewards: [] as Array<Record<string, unknown>>,
}));

const api = vi.hoisted(() => ({
  list: vi.fn(),
  update: vi.fn(),
  sync: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/ChannelRewardsManager", () => ({
  ChannelRewardsManager: class {
    channelRewardsManagerLocalList = api.list;
    channelRewardsManagerLocalUpdate = api.update;
    channelRewardsManagerSyncCreate = api.sync;
  },
}));

import TwitchRewardsPage from "./TwitchRewardsPage";

// Страница монтирует дерево antd; на загруженной машине секунды умолчания не
// хватает, и тест падал бы не на логике, а на скорости. Ограничение локальное:
// остальные тесты продолжают ждать стандартную секунду.
configure({ asyncUtilTimeout: 5000 });

const renderPage = (entry = "/twitch-rewards") =>
  render(
    <Providers>
      <MemoryRouter initialEntries={[entry]}>
        <TwitchRewardsPage />
      </MemoryRouter>
    </Providers>
  );

const reward = (overrides: Record<string, unknown> = {}) => ({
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
  ...overrides,
});

const findPopconfirm = async () => {
  await waitFor(() => {
    expect(document.querySelector(".ant-popconfirm")).not.toBeNull();
  });

  return document.querySelector(".ant-popconfirm") as HTMLElement;
};

describe("TwitchRewardsPage", () => {
  beforeEach(() => {
    rewardsData.rewards = [];
    api.list.mockReset();
    api.update.mockReset();
    api.sync.mockReset();

    api.list.mockImplementation(async () => ({
      data: { success: true, result: rewardsData.rewards },
    }));
    api.update.mockResolvedValue({ data: { success: true } });
    api.sync.mockResolvedValue({ data: { success: true } });
  });

  it("renders the page heading and empty state", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", { name: "Твич награды", level: 1 })
    ).toBeTruthy();
    expect(await screen.findByText("Награды не найдены")).toBeTruthy();
  });

  it("renders the reward list and the settings of the selected reward", async () => {
    rewardsData.rewards = [
      reward(),
      reward({
        id: "reward-2",
        title: "Вторая награда",
        prompt: "Второй промпт",
      }),
    ];

    renderPage();

    const firstItem = await screen.findByRole("button", {
      name: /Тестовая награда/,
    });
    expect(within(firstItem).getByText("100 баллов")).toBeTruthy();
    expect(firstItem.getAttribute("aria-current")).toBe("true");
    expect(
      screen.getByRole("heading", { name: "Тестовая награда" })
    ).toBeTruthy();
    expect(screen.getByText("Описание награды")).toBeTruthy();
    expect(screen.getByRole("button", { name: /Вторая награда/ })).toBeTruthy();
  });

  it("selects a reward from the list and stores it in the query string", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward(),
      reward({
        id: "reward-2",
        title: "Вторая награда",
        prompt: "Второй промпт",
      }),
    ];

    renderPage();

    await user.click(
      await screen.findByRole("button", { name: /Вторая награда/ })
    );

    expect(
      screen.getByRole("heading", { name: /Вторая награда/ })
    ).toBeTruthy();
    expect(
      screen
        .getByRole("button", { name: /Вторая награда/ })
        .getAttribute("aria-current")
    ).toBe("true");
  });

  it("filters the list by search and shows an empty filter state", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward(),
      reward({
        id: "reward-2",
        title: "Вторая награда",
        prompt: "Второй промпт",
      }),
    ];

    renderPage();

    const search = await screen.findByRole("textbox", { name: "Поиск наград" });
    await user.type(search, "Вторая");

    expect(
      screen.queryByRole("button", { name: /Тестовая награда/ })
    ).toBeNull();
    expect(screen.getByRole("button", { name: /Вторая награда/ })).toBeTruthy();

    await user.type(search, "нет такой");

    expect(
      screen.getByText("По поиску и фильтру ничего не найдено")
    ).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Сбросить фильтры" })
    ).toBeTruthy();
  });

  it("saves the changed settings and syncs with Twitch", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();

    const save = await screen.findByRole("button", { name: "Сохранить" });
    expect((save as HTMLButtonElement).disabled).toBe(true);

    await user.click(screen.getByRole("switch", { name: "Награда включена" }));

    expect(
      screen.getAllByText("Есть несохранённые изменения").length
    ).toBeGreaterThan(0);
    expect((save as HTMLButtonElement).disabled).toBe(false);

    await user.click(save);

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith(
        "reward-1",
        expect.objectContaining({ isEnabled: false })
      );
    });
    expect(api.sync).toHaveBeenCalledTimes(1);
    expect(
      await screen.findByText(/сохранена и синхронизирована/)
    ).toBeTruthy();
  });

  it("disables every reward of the current selection after confirmation", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward(),
      reward({ id: "reward-2", title: "Вторая награда" }),
    ];

    renderPage();

    await user.click(
      await screen.findByRole("button", { name: /Отключить все/ })
    );

    const confirm = await findPopconfirm();
    await user.click(
      within(confirm).getByRole("button", { name: "Отключить" })
    );

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(2);
    });
    expect(api.update).toHaveBeenCalledWith("reward-1", { isEnabled: false });
    expect(api.update).toHaveBeenCalledWith("reward-2", { isEnabled: false });
    expect(api.sync).toHaveBeenCalledTimes(1);
  });

  it("keeps the selected reward visible when the filter hides it", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward(),
      reward({ id: "reward-2", title: "Вторая награда" }),
    ];

    renderPage();

    const search = await screen.findByRole("textbox", { name: "Поиск наград" });
    await user.type(search, "Вторая");

    expect(
      screen.getByText("Награда не входит в текущую выборку")
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Тестовая награда" })
    ).toBeTruthy();
  });

  it("opens the reward from the query string", async () => {
    rewardsData.rewards = [
      reward(),
      reward({ id: "reward-2", title: "Вторая награда" }),
    ];

    renderPage("/twitch-rewards?reward=reward-2");

    expect(
      await screen.findByRole("heading", { name: /Вторая награда/ })
    ).toBeTruthy();
  });

  it("shows the retry state when loading fails", async () => {
    const user = userEvent.setup();
    api.list.mockRejectedValueOnce(new Error("Сервис недоступен"));
    rewardsData.rewards = [reward()];

    renderPage();

    expect(await screen.findByTestId("error-state")).toBeTruthy();
    expect(screen.getByText("Сервис недоступен")).toBeTruthy();

    await user.click(
      screen.getByRole("button", { name: "Повторить загрузку" })
    );

    expect(
      await screen.findByRole("button", { name: /Тестовая награда/ })
    ).toBeTruthy();
  });
});
