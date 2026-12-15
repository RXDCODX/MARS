import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import type { ChannelRewardRecord } from "@/shared/api";

import { Providers } from "@/tests/renderWithProviders";

import RewardSettingsPanel from "./RewardSettingsPanel";

const reward: ChannelRewardRecord = {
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

const renderPanel = (
  overrides: Partial<ChannelRewardRecord> = {},
  props: Partial<{
    dirty: boolean;
    isSaving: boolean;
    isBusy: boolean;
    error: string;
    isOutOfFilter: boolean;
  }> = {}
) => {
  const callbacks = {
    onChange: vi.fn(),
    onSave: vi.fn(),
    onDisable: vi.fn(),
    onReset: vi.fn(),
    onShowInFilter: vi.fn(),
  };
  render(
    <Providers>
      <RewardSettingsPanel
        reward={{ ...reward, ...overrides }}
        dirty={props.dirty ?? false}
        isSaving={props.isSaving ?? false}
        isBusy={props.isBusy ?? false}
        error={props.error ?? ""}
        isOutOfFilter={props.isOutOfFilter ?? false}
        {...callbacks}
      />
    </Providers>
  );
  return callbacks;
};

describe("RewardSettingsPanel", () => {
  it("рендерит включённую награду с промптом и деталями", () => {
    renderPanel();

    expect(screen.getByText("Тестовая награда")).toBeTruthy();
    expect(screen.getByText("Включена")).toBeTruthy();
    expect(screen.getByText("Описание награды")).toBeTruthy();
    expect(screen.getByText("Не требуется")).toBeTruthy();
    expect(screen.getByText("tw-1")).toBeTruthy();
    expect(screen.getByText("100 баллов")).toBeTruthy();
  });

  it("рендерит выключенную награду без промпта и без Twitch id", () => {
    renderPanel({
      isEnabled: false,
      prompt: undefined,
      isUserInputRequired: true,
      twitchRewardId: undefined,
      cost: 1500,
    });

    expect(screen.getByText("Выключена")).toBeTruthy();
    expect(screen.getByText("Без промпта")).toBeTruthy();
    expect(screen.getByText("Требуется")).toBeTruthy();
    expect(screen.getByText("—")).toBeTruthy();
    expect(screen.getByText("1 500 баллов")).toBeTruthy();
  });

  it("показывает ошибку и out-of-filter alert с кнопкой «Показать»", async () => {
    const user = userEvent.setup();
    const callbacks = renderPanel(
      {},
      { error: "Ошибка панели", isOutOfFilter: true }
    );

    expect(screen.getByText("Ошибка панели")).toBeTruthy();
    expect(
      screen.getByText("Награда не входит в текущую выборку")
    ).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Показать" }));
    expect(callbacks.onShowInFilter).toHaveBeenCalledTimes(1);
  });

  it("свитч и все чекбоксы ограничений передают свои patch-и", async () => {
    const user = userEvent.setup();
    const callbacks = renderPanel();

    await user.click(screen.getByRole("switch", { name: "Награда включена" }));
    expect(callbacks.onChange).toHaveBeenCalledWith({ isEnabled: false });

    await user.click(screen.getByRole("checkbox", { name: "Лимит на стрим" }));
    expect(callbacks.onChange).toHaveBeenCalledWith({
      isMaxPerStreamEnabled: true,
    });

    await user.click(
      screen.getByRole("checkbox", { name: "Лимит на пользователя" })
    );
    expect(callbacks.onChange).toHaveBeenCalledWith({
      isMaxPerUserPerStreamEnabled: true,
    });

    await user.click(
      screen.getByRole("checkbox", { name: "Cooldown между выдачами" })
    );
    expect(callbacks.onChange).toHaveBeenCalledWith({
      isGlobalCooldownEnabled: true,
    });

    await user.click(
      screen.getByRole("checkbox", { name: "Пропускать очередь запросов" })
    );
    expect(callbacks.onChange).toHaveBeenCalledWith({
      shouldRedemptionsSkipRequestQueue: true,
    });
  });

  it("числовые поля отключены без флагов и передают значения, когда флаги включены", async () => {
    const user = userEvent.setup();
    const callbacks = renderPanel({
      isMaxPerStreamEnabled: true,
      isMaxPerUserPerStreamEnabled: true,
      isGlobalCooldownEnabled: true,
    });

    const setNumber = async (label: string, value: string) => {
      const input = screen.getByRole("spinbutton", { name: label });
      await user.clear(input);
      await user.type(input, value);
      fireEvent.blur(input);
    };

    await setNumber("Максимум наград за стрим", "7");
    expect(callbacks.onChange).toHaveBeenCalledWith({ maxPerStream: 7 });

    await setNumber("Максимум наград на пользователя за стрим", "3");
    expect(callbacks.onChange).toHaveBeenCalledWith({
      maxPerUserPerStream: 3,
    });

    await setNumber("Cooldown в секундах", "30");
    expect(callbacks.onChange).toHaveBeenCalledWith({
      globalCooldownSeconds: 30,
    });
  });

  it("числовые поля заблокированы, пока выключены их флаги", () => {
    renderPanel();

    expect(
      screen.getByRole("spinbutton", { name: "Максимум наград за стрим" })
    ).toBeDisabled();
    expect(
      screen.getByRole("spinbutton", {
        name: "Максимум наград на пользователя за стрим",
      })
    ).toBeDisabled();
    expect(
      screen.getByRole("spinbutton", { name: "Cooldown в секундах" })
    ).toBeDisabled();
  });

  it("кнопки футера: save/reset/disable и их disabled-состояния", async () => {
    const user = userEvent.setup();
    const callbacks = renderPanel({}, { dirty: true });

    expect(screen.getByText("Есть несохранённые изменения")).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Сбросить" }));
    expect(callbacks.onReset).toHaveBeenCalledTimes(1);

    await user.click(screen.getByRole("button", { name: /Сохранить/ }));
    expect(callbacks.onSave).toHaveBeenCalledTimes(1);
  });

  it("без правок save и reset выключены; у выключенной награды выключено и «Отключить»", () => {
    renderPanel({ isEnabled: false });

    expect(screen.getByRole("button", { name: "Сбросить" })).toBeDisabled();
    expect(screen.getByRole("button", { name: /Сохранить/ })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Отключить" })).toBeDisabled();
  });

  it("при isBusy все действия панели заблокированы", () => {
    renderPanel({}, { dirty: true, isBusy: true });

    expect(screen.getByRole("button", { name: "Сбросить" })).toBeDisabled();
    expect(screen.getByRole("button", { name: /Сохранить/ })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Отключить" })).toBeDisabled();
  });

  it("isSaving показывает loading у кнопки сохранения", () => {
    renderPanel({}, { dirty: true, isSaving: true });

    const save = screen.getByRole("button", { name: /Сохранить/ });
    expect(save.className).toContain("ant-btn-loading");
  });
});
