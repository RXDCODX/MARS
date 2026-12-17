import {
  configure,
  fireEvent,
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
    expect(
      (screen.getByRole("textbox", { name: "Описание" }) as HTMLTextAreaElement)
        .value
    ).toBe("Описание награды");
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
    const [, updatePayload] = api.update.mock.calls[0] as [
      string,
      Record<string, unknown>,
    ];
    expect(updatePayload).not.toHaveProperty("backgroundColor");
    expect(api.sync).toHaveBeenCalledTimes(1);
    expect(
      await screen.findByText(/сохранена и синхронизирована/)
    ).toBeTruthy();
  });

  it("не отправляет backgroundColor при сохранении других полей награды без цвета", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward({ backgroundColor: undefined })];

    renderPage();

    await user.click(
      await screen.findByRole("switch", { name: "Награда включена" })
    );
    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith(
        "reward-1",
        expect.objectContaining({ isEnabled: false })
      );
    });
    const [, updatePayload] = api.update.mock.calls[0] as [
      string,
      Record<string, unknown>,
    ];
    expect(updatePayload).not.toHaveProperty("backgroundColor");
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

describe("TwitchRewardsPage (фильтры, bulk, панель, синхронизация)", () => {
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

  it("сегмент статуса фильтрует список, сводка показывает счётчики", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward(),
      reward({ id: "reward-2", title: "Выключенная", isEnabled: false }),
    ];

    renderPage();
    await screen.findByRole("button", { name: /Тестовая награда/ });

    expect(screen.getByTestId("rewards-summary")).toHaveTextContent(
      "2 наград · 1 включено · 1 выключено"
    );

    await user.click(screen.getByText("Выключенные"));

    expect(
      screen.queryByRole("button", { name: /Тестовая награда/ })
    ).toBeNull();
    expect(screen.getByRole("button", { name: /Выключенная/ })).toBeTruthy();
    expect(screen.getByText("Показано 1 из 2")).toBeTruthy();

    await user.click(screen.getByText("Включённые"));
    expect(
      screen.getByRole("button", { name: /Тестовая награда/ })
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Выключенная/ })).toBeNull();
  });

  it("кнопка «Сбросить фильтры» в пустом результате возвращает список", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    const search = await screen.findByRole("textbox", { name: "Поиск наград" });
    await user.type(search, "нет такой");

    await user.click(screen.getByRole("button", { name: "Сбросить фильтры" }));

    expect(
      screen.getByRole("button", { name: /Тестовая награда/ })
    ).toBeTruthy();
  });

  it("кнопка «Показать» снимает фильтр, скрывающий выбранную награду", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward(),
      reward({ id: "reward-2", title: "Вторая награда" }),
    ];

    renderPage();
    const search = await screen.findByRole("textbox", { name: "Поиск наград" });
    await user.type(search, "Вторая");

    await user.click(screen.getByRole("button", { name: "Показать" }));

    expect(
      screen.getByRole("button", { name: /Тестовая награда/ })
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: /Вторая награда/ })).toBeTruthy();
  });

  it("кнопка обновления перезапрашивает список, падение показывает тост", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    await screen.findByRole("button", { name: /Тестовая награда/ });

    const before = api.list.mock.calls.length;
    await user.click(
      screen.getByRole("button", { name: "Обновить список наград" })
    );
    await waitFor(() => {
      expect(api.list.mock.calls.length).toBeGreaterThan(before);
    });

    api.list.mockRejectedValueOnce(new Error("Обновление упало"));
    await user.click(
      screen.getByRole("button", { name: "Обновить список наград" })
    );
    await waitFor(() => {
      expect(document.body.textContent).toContain("Обновление упало");
    });
  });

  it("синхронизация вызывает sync; падение показывает тост", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    await screen.findByRole("button", { name: /Тестовая награда/ });

    await user.click(screen.getByRole("button", { name: /Синхронизировать/ }));
    await waitFor(() => {
      expect(api.sync).toHaveBeenCalledTimes(1);
    });

    api.sync.mockRejectedValueOnce(new Error("Twitch не ответил"));
    await user.click(screen.getByRole("button", { name: /Синхронизировать/ }));
    await waitFor(() => {
      expect(document.body.textContent).toContain("Twitch не ответил");
    });
  });

  it("bulk-включение подтверждает и включает всю выборку; отмена не трогает API", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward({ isEnabled: false }),
      reward({ id: "reward-2", title: "Вторая", isEnabled: false }),
    ];

    renderPage();
    await screen.findByRole("button", { name: /Тестовая награда/ });

    await user.click(
      await screen.findByRole("button", { name: /Включить все/ })
    );
    const pop = await findPopconfirm();
    await user.click(within(pop).getByRole("button", { name: "Отмена" }));
    expect(api.update).not.toHaveBeenCalled();

    await user.click(
      await screen.findByRole("button", { name: /Включить все/ })
    );
    const pop2 = await findPopconfirm();
    await user.click(within(pop2).getByRole("button", { name: "Включить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(2);
    });
    expect(api.update).toHaveBeenCalledWith("reward-1", { isEnabled: true });
    expect(api.update).toHaveBeenCalledWith("reward-2", { isEnabled: true });
    expect(api.sync).toHaveBeenCalledTimes(1);
  });

  it("отключение награды из панели идёт через Popconfirm и update isEnabled=false", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    await screen.findByRole("heading", { name: "Тестовая награда" });

    await user.click(screen.getByRole("button", { name: "Отключить" }));
    const pop = await findPopconfirm();
    await user.click(within(pop).getByRole("button", { name: "Отмена" }));
    expect(api.update).not.toHaveBeenCalled();

    await user.click(screen.getByRole("button", { name: "Отключить" }));
    const pop2 = await findPopconfirm();
    await user.click(within(pop2).getByRole("button", { name: "Отключить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith("reward-1", {
        isEnabled: false,
      });
    });
    expect(api.sync).toHaveBeenCalledTimes(1);
  });

  it("«Сбросить» в панели убирает несохранённые правки", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    const save = await screen.findByRole("button", { name: "Сохранить" });
    await user.click(screen.getByRole("switch", { name: "Награда включена" }));
    expect(save).not.toBeDisabled();
    expect(screen.getByTestId("rewards-summary")).toHaveTextContent(
      "1 изменено"
    );

    await user.click(screen.getByRole("button", { name: "Сбросить" }));

    expect(save).toBeDisabled();
    expect(screen.queryByText("Есть несохранённые изменения")).toBeNull();
  });

  it("падение сохранения показывает ошибку в панели и не синхронизирует", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];
    api.update.mockRejectedValue(new Error("Сохранение отклонено"));

    renderPage();
    await user.click(
      await screen.findByRole("switch", { name: "Награда включена" })
    );
    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(
      (await screen.findAllByText("Сохранение отклонено")).length
    ).toBeGreaterThan(0);
    expect(api.sync).not.toHaveBeenCalled();
  });

  it("сохранение без обновления списка показывает частичный успех", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    await user.click(
      await screen.findByRole("switch", { name: "Награда включена" })
    );

    api.list.mockRejectedValueOnce(new Error("Список лёг"));
    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain(
        "Настройки сохранены, но список не обновился"
      );
    });
  });

  it("черновик награды сохраняется при переключении между наградами", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward(),
      reward({ id: "reward-2", title: "Вторая награда" }),
    ];

    renderPage();
    await user.click(
      await screen.findByRole("switch", { name: "Награда включена" })
    );

    await user.click(screen.getByRole("button", { name: /Вторая награда/ }));
    await user.click(screen.getByRole("button", { name: /Тестовая награда/ }));

    expect(
      screen.getAllByText("Есть несохранённые изменения").length
    ).toBeGreaterThan(0);
    expect(
      screen.getByRole("button", { name: "Сохранить" })
    ).not.toBeDisabled();
  });

  it("лимит на стрим: чекбокс и число уходят в payload сохранения", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    await screen.findByRole("heading", { name: "Тестовая награда" });

    await user.click(screen.getByRole("checkbox", { name: "Лимит на стрим" }));

    const maxInput = screen.getByRole("spinbutton", {
      name: "Максимум наград за стрим",
    });
    await user.type(maxInput, "5");

    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith(
        "reward-1",
        expect.objectContaining({
          isMaxPerStreamEnabled: true,
          maxPerStream: 5,
        })
      );
    });
  });

  it("правка названия, описания и цвета сразу видна и уходит в payload сохранения", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    await screen.findByRole("heading", { name: "Тестовая награда" });

    const titleInput = screen.getByRole("textbox", { name: "Название" });
    await user.clear(titleInput);
    await user.type(titleInput, "Новая награда");
    expect(screen.getByRole("heading", { name: "Новая награда" })).toBeTruthy();

    const promptInput = screen.getByRole("textbox", { name: "Описание" });
    await user.clear(promptInput);
    await user.type(promptInput, "Новое описание");

    fireEvent.change(screen.getByLabelText("Цвет награды"), {
      target: { value: "#00ff00" },
    });

    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith(
        "reward-1",
        expect.objectContaining({
          title: "Новая награда",
          prompt: "Новое описание",
          backgroundColor: "#00FF00",
        })
      );
    });
  });

  it("очищенное описание отправляется пустой строкой", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    await screen.findByRole("heading", { name: "Тестовая награда" });

    await user.clear(screen.getByRole("textbox", { name: "Описание" }));
    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith(
        "reward-1",
        expect.objectContaining({ prompt: "" })
      );
    });
  });

  it("список помечает награду с вводом от зрителя и выключенную", async () => {
    rewardsData.rewards = [
      reward({ isUserInputRequired: true, isEnabled: false }),
    ];

    renderPage();

    const item = await screen.findByRole("button", {
      name: /Тестовая награда/,
    });
    expect(within(item).getByText("Требует ввод")).toBeTruthy();
    expect(within(item).getByText("Выключена")).toBeTruthy();
  });
});

describe("TwitchRewardsPage narrow drawer onClose", () => {
  it("closes drawer via onClose", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("matchMedia", (query: string) => ({
      matches: query.includes("1024"),
      media: query,
      onchange: null,
      addEventListener: () => undefined,
      removeEventListener: () => undefined,
      addListener: () => undefined,
      removeListener: () => undefined,
      dispatchEvent: () => true,
    }));
    rewardsData.rewards = [
      reward(),
      reward({ id: "reward-2", title: "Вторая награда" }),
    ];
    api.list.mockReset();
    api.list.mockImplementation(async () => ({
      data: { success: true, result: rewardsData.rewards },
    }));
    try {
      renderPage();
      await user.click(
        await screen.findByRole("button", { name: /Вторая награда/ })
      );
      // Drawer rendered in narrow mode; close button from antd Drawer
      const closeBtn = await screen.findByRole("button", { name: /close/i });
      await user.click(closeBtn);
      await waitFor(() => {
        expect(screen.queryByRole("button", { name: /close/i })).toBeNull();
      });
    } finally {
      vi.unstubAllGlobals();
    }
  });
});

describe("TwitchRewardsPage (dropDraftField, ошибки disable/bulk, bulk-черновики)", () => {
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

  const disableViaPanel = async (user: ReturnType<typeof userEvent.setup>) => {
    await user.click(screen.getByRole("button", { name: "Отключить" }));
    const pop = await findPopconfirm();
    await user.click(within(pop).getByRole("button", { name: "Отключить" }));
  };

  it("disable с черновиком только из isEnabled удаляет черновик целиком", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward({ isEnabled: false })];

    renderPage();
    await user.click(
      await screen.findByRole("switch", { name: "Награда включена" })
    );
    const save = screen.getByRole("button", { name: "Сохранить" });
    expect(save).not.toBeDisabled();

    await disableViaPanel(user);

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith("reward-1", {
        isEnabled: false,
      });
    });
    expect(api.sync).toHaveBeenCalledTimes(1);
    await waitFor(() => {
      expect(screen.getByRole("button", { name: "Сохранить" })).toBeDisabled();
    });
    expect(screen.queryByText("Есть несохранённые изменения")).toBeNull();
  });

  it("disable с лишним полем черновика оставляет остальные правки", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward({ isEnabled: false })];

    renderPage();
    await user.click(
      await screen.findByRole("switch", { name: "Награда включена" })
    );
    await user.click(screen.getByRole("checkbox", { name: "Лимит на стрим" }));

    await disableViaPanel(user);

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith("reward-1", {
        isEnabled: false,
      });
    });
    // isEnabled убран из черновика, но лимит остался — награда всё ещё грязная.
    await waitFor(() => {
      expect(
        screen.getByRole("button", { name: "Сохранить" })
      ).not.toBeDisabled();
    });
    expect(screen.getByTestId("rewards-summary")).toHaveTextContent(
      "1 изменено"
    );
  });

  it("падение отключения показывает ошибку в панели и не синхронизирует", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];
    api.update.mockRejectedValue(new Error("Отключение отклонено"));

    renderPage();
    await screen.findByRole("heading", { name: "Тестовая награда" });

    await disableViaPanel(user);

    expect(
      (await screen.findAllByText("Отключение отклонено")).length
    ).toBeGreaterThan(0);
    expect(api.sync).not.toHaveBeenCalled();
  });

  it("bulk-включение чистит isEnabled из черновиков, прочие правки остаются", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [
      reward({ isEnabled: false }),
      reward({ id: "reward-2", title: "Вторая награда", isEnabled: false }),
    ];

    renderPage();
    await screen.findByRole("heading", { name: "Тестовая награда" });

    // reward-1: черновик только isEnabled.
    await user.click(screen.getByRole("switch", { name: "Награда включена" }));
    // reward-2: isEnabled + лимит на стрим.
    await user.click(screen.getByRole("button", { name: /Вторая награда/ }));
    await user.click(screen.getByRole("switch", { name: "Награда включена" }));
    await user.click(screen.getByRole("checkbox", { name: "Лимит на стрим" }));

    await user.click(
      await screen.findByRole("button", { name: /Включить все/ })
    );
    const pop = await findPopconfirm();
    await user.click(within(pop).getByRole("button", { name: "Включить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledTimes(2);
    });
    expect(api.sync).toHaveBeenCalledTimes(1);

    // Остался только черновик reward-2 (лимит): reward-1 чист.
    await waitFor(() => {
      expect(screen.getByTestId("rewards-summary")).toHaveTextContent(
        "1 изменено"
      );
    });
    await user.click(screen.getByRole("button", { name: /Тестовая награда/ }));
    expect(screen.getByRole("button", { name: "Сохранить" })).toBeDisabled();

    await user.click(screen.getByRole("button", { name: /Вторая награда/ }));
    expect(
      screen.getByRole("button", { name: "Сохранить" })
    ).not.toBeDisabled();
  });

  it("падение bulk-действия показывает тост и не синхронизирует", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward({ isEnabled: false })];
    api.update.mockRejectedValue(new Error("Массовое действие упало"));

    renderPage();
    await screen.findByRole("button", { name: /Тестовая награда/ });

    await user.click(
      await screen.findByRole("button", { name: /Включить все/ })
    );
    const pop = await findPopconfirm();
    await user.click(within(pop).getByRole("button", { name: "Включить" }));

    await waitFor(() => {
      expect(document.body.textContent).toContain("Массовое действие упало");
    });
    expect(api.sync).not.toHaveBeenCalled();
  });

  it("bulk-подтверждение при опустевшей выборке не трогает API", async () => {
    const user = userEvent.setup();
    rewardsData.rewards = [reward()];

    renderPage();
    const search = await screen.findByRole("textbox", {
      name: "Поиск наград",
    });

    await user.click(
      await screen.findByRole("button", { name: /Включить все/ })
    );
    await findPopconfirm();

    // Выборка пустеет уже после открытия Popconfirm: runBulk должен выйти
    // по targets.length === 0, а не вызывать update.
    fireEvent.change(search, { target: { value: "нет такой" } });
    const pop = await findPopconfirm();
    await user.click(within(pop).getByRole("button", { name: "Включить" }));

    expect(api.update).not.toHaveBeenCalled();
    expect(api.sync).not.toHaveBeenCalled();
  });
});
