import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { useWaifuRollStore } from "../store/useWaifuRollStore";
import WaifuRollHeader from "./WaifuRollHeader";
import WaifuRollSlider from "./WaifuRollSlider";

describe("WaifuRollHeader", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      mode: "waifu",
      startCreate: vi.fn() as never,
      loadWaifus: vi.fn().mockResolvedValue(undefined) as never,
      loadHusbands: vi.fn().mockResolvedValue(undefined) as never,
      setMode: vi.fn() as never,
    });
  });

  it("обновление в режиме waifu зовёт loadWaifus, создать зовёт startCreate", () => {
    renderWithProviders(<WaifuRollHeader />);
    expect(screen.getByTestId("page-title")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-refresh"));
    expect(useWaifuRollStore.getState().loadWaifus).toHaveBeenCalled();

    fireEvent.click(screen.getByTestId("button-create"));
    expect(useWaifuRollStore.getState().startCreate).toHaveBeenCalled();
  });

  it("в режиме husband обновление зовёт loadHusbands, кнопки создать нет", () => {
    useWaifuRollStore.setState({ mode: "husband" });
    renderWithProviders(<WaifuRollHeader />);
    expect(screen.queryByTestId("button-create")).toBeNull();

    fireEvent.click(screen.getByTestId("button-refresh"));
    expect(useWaifuRollStore.getState().loadHusbands).toHaveBeenCalled();
    expect(useWaifuRollStore.getState().loadWaifus).not.toHaveBeenCalled();
  });
});

describe("WaifuRollSlider", () => {
  // rc-segmented onChange в jsdom не доводится до обработчика ни кликом
  // по подписи, ни по скрытому input — как antd Menu/Select выше.
  it("рендерит оба сегмента текущего режима", () => {
    renderWithProviders(<WaifuRollSlider />);
    expect(screen.getByTestId("waifu-roll-slider")).toBeTruthy();
    expect(screen.getByText("Вайфу")).toBeTruthy();
    expect(screen.getByText("Мужи")).toBeTruthy();
  });
});
