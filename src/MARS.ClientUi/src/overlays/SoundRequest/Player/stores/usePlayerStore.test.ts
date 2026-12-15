import { beforeEach, describe, expect, it } from "vitest";

import { StreamerConsoleViewMode, usePlayerStore } from "./usePlayerStore";

describe("usePlayerStore", () => {
  beforeEach(() => {
    usePlayerStore.setState({
      playerState: null,
      queue: [],
      history: [],
      viewMode: StreamerConsoleViewMode.Default,
      volume: 0,
      loading: false,
      actions: null,
    });
  });

  it("управляет очередью", () => {
    usePlayerStore
      .getState()
      .setQueue([{ id: "1" } as any, { id: "2" } as any]);
    usePlayerStore.getState().removeFromQueue("1");
    expect(usePlayerStore.getState().queue).toHaveLength(1);
    usePlayerStore.getState().rollbackQueue([{ id: "3" } as any]);
    expect(usePlayerStore.getState().queue[0].id).toBe("3");
  });

  it("добавляет в историю без дубликатов", () => {
    const item = { id: "1" } as any;
    usePlayerStore.getState().addToHistory(item);
    usePlayerStore.getState().addToHistory(item);
    expect(usePlayerStore.getState().history).toHaveLength(1);
  });

  it("переключает режим отображения", () => {
    usePlayerStore.getState().cycleViewMode();
    expect(usePlayerStore.getState().viewMode).toBe(
      StreamerConsoleViewMode.WithHistory
    );
    usePlayerStore.getState().cycleViewMode();
    expect(usePlayerStore.getState().viewMode).toBe(
      StreamerConsoleViewMode.Reversed
    );
    usePlayerStore.getState().cycleViewMode();
    expect(usePlayerStore.getState().viewMode).toBe(
      StreamerConsoleViewMode.Default
    );
  });

  it("устанавливает громкость и загрузку", () => {
    usePlayerStore.getState().setVolume(50);
    usePlayerStore.getState().setLoading(true);
    expect(usePlayerStore.getState().volume).toBe(50);
    expect(usePlayerStore.getState().loading).toBe(true);
  });

  it("регистрирует actions", () => {
    const actions = { handleSkip: () => {} } as any;
    usePlayerStore.getState().registerActions(actions);
    expect(usePlayerStore.getState().actions).toBe(actions);
  });
});
