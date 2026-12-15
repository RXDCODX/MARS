import { beforeEach, describe, expect, it } from "vitest";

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
});
