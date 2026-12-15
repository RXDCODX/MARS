import { beforeEach, describe, expect, it, vi } from "vitest";

import { useAdhdLayoutStore } from "./adhdLayoutStore";

vi.mock("@/shared/api/realtime/overlayEventBus", () => ({
  subscribeToOverlayEvent: vi.fn(),
}));

vi.mock("@/shared/stores/overlayHubStore", () => ({
  useOverlayHubStore: {
    getState: vi.fn(() => ({ status: "disconnected" })),
  },
}));

describe("adhdLayoutStore", () => {
  beforeEach(() => {
    useAdhdLayoutStore.setState({ config: { ...useAdhdLayoutStore.getState().config } });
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
    useAdhdLayoutStore.getState().handleReceiveConfig({ showQuiz: false } as any);
    expect(useAdhdLayoutStore.getState().config.showQuiz).toBe(false);
  });

  it("_sendToServer возвращает false без соединения", async () => {
    const result = await useAdhdLayoutStore.getState()._sendToServer({} as any);
    expect(result).toBe(false);
  });
});