import { beforeEach, describe, expect, it } from "vitest";

import { useWaifuPrizesStore } from "./waifuPrizesStore";

const prize = (id: string) =>
  ({
    id: Number(id),
    image: `https://example.com/${id}.png`,
    text: id,
  }) as never;

describe("waifuPrizesStore addPrizes/shuffle/clear", () => {
  beforeEach(() => {
    useWaifuPrizesStore.setState({ prizes: [], status: "idle", error: null });
  });

  it("addPrizes добавляет новые и исключает дубликаты", () => {
    const s = useWaifuPrizesStore.getState();
    s.addPrizes([prize("1"), prize("2")]);
    expect(useWaifuPrizesStore.getState().prizes).toHaveLength(2);
    s.addPrizes([prize("2"), prize("3")]);
    const prizes = useWaifuPrizesStore.getState().prizes as Array<{
      id: unknown;
    }>;
    expect(prizes).toHaveLength(3);
    expect(prizes.map(p => p.id)).toEqual([1, 2, 3]);
  });

  it("addPrizes только дубликаты — ранний return без изменения", () => {
    useWaifuPrizesStore.getState().addPrizes([prize("1")]);
    const before = useWaifuPrizesStore.getState().prizes;
    useWaifuPrizesStore.getState().addPrizes([prize("1")]);
    expect(useWaifuPrizesStore.getState().prizes).toBe(before);
  });

  it("shuffle сохраняет все элементы, clear сбрасывает состояние", () => {
    useWaifuPrizesStore.setState({
      prizes: [prize("1"), prize("2"), prize("3")] as never,
      status: "ready",
    });
    useWaifuPrizesStore.getState().shuffle();
    expect(useWaifuPrizesStore.getState().prizes).toHaveLength(3);
    useWaifuPrizesStore.getState().clear();
    const s = useWaifuPrizesStore.getState();
    expect(s.prizes).toEqual([]);
    expect(s.status).toBe("idle");
    expect(s.error).toBeNull();
  });
});
