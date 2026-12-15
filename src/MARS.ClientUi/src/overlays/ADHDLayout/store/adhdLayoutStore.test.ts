import { act, renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

import {
  useAdhdConfig,
  useAdhdConfigActions,
  useAdhdLayoutStore,
} from "./adhdLayoutStore";

const captured = vi.hoisted(() => ({
  handler: null as ((payload: unknown) => void) | null,
}));

vi.mock("@/shared/api/realtime/overlayEventBus", () => ({
  subscribeToOverlayEvent: (
    _event: string,
    handler: (payload: unknown) => void
  ) => {
    captured.handler = handler;
    return () => undefined;
  },
}));

vi.mock("@/shared/stores/overlayHubStore", () => ({
  useOverlayHubStore: {
    getState: vi.fn(() => ({ status: "disconnected" })),
  },
}));

describe("adhdLayoutStore", () => {
  beforeEach(() => {
    useAdhdLayoutStore.setState({
      config: { ...useAdhdLayoutStore.getState().config },
    });
  });

  it("переключает компонент", () => {
    const before = useAdhdLayoutStore.getState().config.showQuiz;
    useAdhdLayoutStore.getState().toggleComponent("showQuiz");
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBe(!before);
  });

  it("устанавливает все компоненты", () => {
    useAdhdLayoutStore.getState().setAllComponents(false);
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBe(false);
    expect(useAdhdLayoutStore.getState().config.showTimer).toBe(false);
  });

  it("ограничивает количество dvd-логотипов", () => {
    useAdhdLayoutStore.getState().setDvdLogosCount(100);
    expect(useAdhdLayoutStore.getState().config.dvdLogosCount).toBe(20);
    useAdhdLayoutStore.getState().setDvdLogosCount(0);
    expect(useAdhdLayoutStore.getState().config.dvdLogosCount).toBe(1);
  });

  it("сбрасывает к значениям по умолчанию", () => {
    useAdhdLayoutStore.getState().setAllComponents(false);
    useAdhdLayoutStore.getState().resetToDefaults();
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBe(true);
  });

  it("применяет конфигурацию", () => {
    useAdhdLayoutStore
      .getState()
      .handleReceiveConfig({ showQuiz: false } as any);
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBe(false);
  });

  it("_sendToServer возвращает false без соединения", async () => {
    const result = await useAdhdLayoutStore.getState()._sendToServer({} as any);
    expect(result).toBe(false);
  });

  it("_sendToServer при соединении вызывает invoke и возвращает его результат", async () => {
    const invoke = vi.fn().mockResolvedValue(true);
    vi.mocked(useOverlayHubStore.getState).mockReturnValue({
      status: "connected",
      invoke,
    } as never);
    await expect(
      useAdhdLayoutStore.getState()._sendToServer({ showQuiz: true } as never)
    ).resolves.toBe(true);
    expect(invoke).toHaveBeenCalledWith("UpdateAdhdConfig", { showQuiz: true });
  });

  it("_sendToServer при ошибке invoke возвращает false", async () => {
    const invoke = vi.fn().mockRejectedValue(new Error("down"));
    vi.mocked(useOverlayHubStore.getState).mockReturnValue({
      status: "connected",
      invoke,
    } as never);
    await expect(
      useAdhdLayoutStore.getState()._sendToServer({} as never)
    ).resolves.toBe(false);
  });

  it("handleConfigUpdated и setConfig применяют конфигурацию", () => {
    useAdhdLayoutStore
      .getState()
      .handleConfigUpdated({ showTimer: false } as never);
    expect(useAdhdLayoutStore.getState().config.showTimer).toBe(false);
    useAdhdLayoutStore.getState().setConfig({ showTimer: true } as never);
    expect(useAdhdLayoutStore.getState().config.showTimer).toBe(true);
  });

  it("подписка AdhdConfig: null/пустой payload игнорирует, config применяет", () => {
    useAdhdLayoutStore.getState().resetToDefaults();
    act(() => captured.handler?.(null));
    act(() => captured.handler?.({}));
    act(() => captured.handler?.({ config: null }));
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBe(true);

    act(() => captured.handler?.({ config: { showQuiz: false } }));
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBe(false);
  });

  it("хуки useAdhdConfig/useAdhdConfigActions отдают конфиг и действия", () => {
    useAdhdLayoutStore.getState().resetToDefaults();
    const config = renderHook(() => useAdhdConfig());
    expect(config.result.current.showQuiz).toBeDefined();
    const actions = renderHook(() => useAdhdConfigActions());
    actions.result.current.toggleComponent("showQuiz");
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBeDefined();
    expect(typeof actions.result.current.resetToDefaults).toBe("function");
  });
});
