import { beforeEach, describe, expect, it, vi } from "vitest";

import { useScoreboardStore } from "./scoreboardStore";

describe("scoreboardStore", () => {
  beforeEach(() => {
    useScoreboardStore.setState({
      ...useScoreboardStore.getState(),
      player1: {
        name: "P1",
        sponsor: "",
        score: 0,
        tag: "",
        flag: "ru",
        final: "none",
        _lastEdit: 0,
        _receivedAt: 0,
      },
      player2: {
        name: "P2",
        sponsor: "",
        score: 0,
        tag: "",
        flag: "jp",
        final: "none",
        _lastEdit: 0,
        _receivedAt: 0,
      },
      meta: { title: "", fightRule: "", _lastEdit: 0, _receivedAt: 0 },
      isVisible: true,
      animationDuration: 800,
      _connection: null,
    });
  });

  it("обновляет игрока 1", () => {
    useScoreboardStore.getState().setPlayer1({ score: 5 });
    expect(useScoreboardStore.getState().player1.score).toBe(5);
  });

  it("обновляет игрока 2", () => {
    useScoreboardStore.getState().setPlayer2({ score: 3 });
    expect(useScoreboardStore.getState().player2.score).toBe(3);
  });

  it("меняет игроков местами", () => {
    const p1 = useScoreboardStore.getState().player1;
    const p2 = useScoreboardStore.getState().player2;
    useScoreboardStore.getState().swapPlayers();
    expect(useScoreboardStore.getState().player1.name).toBe(p2.name);
    expect(useScoreboardStore.getState().player2.name).toBe(p1.name);
  });

  it("обновляет мета", () => {
    useScoreboardStore.getState().setMeta({ title: "Title" });
    expect(useScoreboardStore.getState().meta.title).toBe("Title");
  });

  it("управляет видимостью и длительностью", () => {
    useScoreboardStore.getState().setVisibility(false);
    useScoreboardStore.getState().setAnimationDuration(500);
    expect(useScoreboardStore.getState().isVisible).toBe(false);
    expect(useScoreboardStore.getState().animationDuration).toBe(500);
  });

  it("сбрасывает состояние", () => {
    useScoreboardStore.getState().setPlayer1({ score: 9 });
    useScoreboardStore.getState().reset();
    expect(useScoreboardStore.getState().player1.score).toBe(0);
  });

  it("обновляет цвет и макет", () => {
    useScoreboardStore.getState().setColor({ name: "Blue" } as never);
    expect(useScoreboardStore.getState().color.name).toBe("Blue");
    useScoreboardStore.getState().handleColorChange({ name: "Red" } as never);
    expect(useScoreboardStore.getState().color.name).toBe("Red");
    useScoreboardStore.getState().setLayout({} as never);
    expect(useScoreboardStore.getState().layout).toBeTruthy();
  });

  it("_createServerState собирает снимок", () => {
    const state = useScoreboardStore.getState()._createServerState();
    expect(state.player1.name).toBe("P1");
    expect(state.player2.name).toBe("P2");
  });

  it("_sendToServer без соединения ставит в очередь и возвращает false", async () => {
    const ok = await useScoreboardStore
      .getState()
      ._sendToServer("UpdateState", {} as never);
    expect(ok).toBe(false);
  });

  it("flush отправляет накопленные команды через подменное соединение", async () => {
    await useScoreboardStore.getState()._sendToServer("SetVisibility", true);
    const send = vi.fn().mockResolvedValue(undefined);
    useScoreboardStore
      .getState()
      ._setConnection({ current: () => ({ send }) } as never);
    await useScoreboardStore.getState()._flushPendingServerCommands();
    expect(send).toHaveBeenCalled();
  });

  it("handleReceiveState применяет состояние и троттлит повторные вызовы", () => {
    const now = vi.spyOn(Date, "now");
    now.mockReturnValue(1000);
    useScoreboardStore.getState().handleReceiveState({
      player1: {
        name: "New",
        sponsor: "",
        score: 7,
        tag: "",
        flag: "ru",
        final: "none",
      } as never,
      meta: { title: "T", fightRule: "" } as never,
      isVisible: false,
      animationDuration: 123,
    });
    expect(useScoreboardStore.getState().player1.score).toBe(7);
    expect(useScoreboardStore.getState().isVisible).toBe(false);
    expect(useScoreboardStore.getState().hasReceivedInitialState).toBe(true);
    // в пределах окна 100мс второй вызов игнорируется
    useScoreboardStore.getState().handleReceiveState({
      player1: {
        name: "Ignored",
        sponsor: "",
        score: 99,
        tag: "",
        flag: "ru",
        final: "none",
      } as never,
    });
    expect(useScoreboardStore.getState().player1.score).toBe(7);
    now.mockRestore();
  });
});
