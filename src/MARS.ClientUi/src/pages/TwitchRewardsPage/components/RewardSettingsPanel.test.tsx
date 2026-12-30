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
  bindingStatus: "Unknown",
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
    expect(
      (screen.getByRole("textbox", { name: "Описание" }) as HTMLTextAreaElement)
        .value
    ).toBe("Описание награды");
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

  it("поля названия, описания и цвета передают свои patch-и", () => {
    const callbacks = renderPanel();

    fireEvent.change(screen.getByRole("textbox", { name: "Название" }), {
      target: { value: "Новое название" },
    });
    expect(callbacks.onChange).toHaveBeenLastCalledWith({
      title: "Новое название",
    });

    fireEvent.change(screen.getByRole("textbox", { name: "Описание" }), {
      target: { value: "Новое описание" },
    });
    expect(callbacks.onChange).toHaveBeenLastCalledWith({
      prompt: "Новое описание",
    });

    fireEvent.change(screen.getByLabelText("Цвет награды"), {
      target: { value: "#00ff00" },
    });
    expect(callbacks.onChange).toHaveBeenLastCalledWith({
      backgroundColor: "#00FF00",
    });
  });

  it("показывает дефолтный цвет #9146FF и доступную hex-подпись", () => {
    renderPanel({ backgroundColor: undefined });

    const colorInput = screen.getByLabelText(
      "Цвет награды"
    ) as HTMLInputElement;
    expect(colorInput.value.toLowerCase()).toBe("#9146ff");
    expect(screen.getByText("#9146FF").getAttribute("aria-hidden")).toBeNull();
  });

  it("блокирует сохранение при пустом названии и показывает ошибку", () => {
    renderPanel({ title: " ".repeat(3) }, { dirty: true });

    expect(screen.getByText(/Название не может быть пустым/)).toBeTruthy();
    expect(screen.getByRole("textbox", { name: "Название" })).toHaveAttribute(
      "aria-invalid",
      "true"
    );
    expect(screen.getByRole("button", { name: /Сохранить/ })).toBeDisabled();
  });

  it("блокирует сохранение при невалидном цвете и показывает ошибку", () => {
    renderPanel({ backgroundColor: "red" }, { dirty: true });

    expect(
      screen.getByText("Цвет должен быть в формате #RRGGBB.")
    ).toBeTruthy();
    expect(screen.getByLabelText("Цвет награды")).toHaveAttribute(
      "aria-invalid",
      "true"
    );
    expect(screen.getByRole("button", { name: /Сохранить/ })).toBeDisabled();
  });

  it("разрешает сохранить награду с пустым описанием", () => {
    renderPanel({ prompt: undefined }, { dirty: true });

    const description = screen.getByRole("textbox", {
      name: "Описание",
    }) as HTMLTextAreaElement;
    expect(description.value).toBe("");
    expect(
      screen.getByRole("button", { name: /Сохранить/ })
    ).not.toBeDisabled();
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
