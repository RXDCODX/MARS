import { describe, expect, it, vi } from "vitest";

import {
  gaoAlertReducer,
  initialState,
  type GaoAlertState,
} from "./GaoAlertReducer";

const dto = (id: string) => ({ id }) as never;
const add = (payload: unknown) => ({ type: 0, payload }) as never;
const remove = (payload: unknown) => ({ type: 1, payload }) as never;

describe("gaoAlertReducer", () => {
  it("add на пустом состоянии делает текущим", () => {
    vi.spyOn(console, "warn").mockImplementation(() => {});
    const next = gaoAlertReducer(initialState, add(dto("1")));
    expect(next.current).toEqual(dto("1"));
    expect(next.isProcessing).toBe(true);
  });

  it("add while processing ставит в очередь; дубли игнорируются", () => {
    vi.spyOn(console, "warn").mockImplementation(() => {});
    const first = gaoAlertReducer(initialState, add(dto("1")));
    const second = gaoAlertReducer(first, add(dto("2")));
    expect(second.queue).toHaveLength(1);
    expect(second.current).toEqual(dto("1"));

    expect(gaoAlertReducer(second, add(dto("1")))).toBe(second);
    expect(gaoAlertReducer(second, add(dto("2")))).toBe(second);
    expect(gaoAlertReducer(second, add(undefined))).toBe(second);
  });

  it("remove с очередью показывает следующий", () => {
    vi.spyOn(console, "warn").mockImplementation(() => {});
    let state = gaoAlertReducer(initialState, add(dto("1")));
    state = gaoAlertReducer(state, add(dto("2")));
    state = gaoAlertReducer(state, add(dto("3")));
    const next = gaoAlertReducer(state, remove(dto("1")));
    expect(next.current).toEqual(dto("2"));
    expect(next.queue.map(q => (q as { id: string }).id)).toEqual(["2", "3"]);
  });

  it("remove последнего очищает состояние", () => {
    vi.spyOn(console, "warn").mockImplementation(() => {});
    const first = gaoAlertReducer(initialState, add(dto("1")));
    const next = gaoAlertReducer(first, remove(dto("1")));
    expect(next).toEqual({ queue: [], current: null, isProcessing: false });
  });

  it("remove undefined payload возвращает копию состояния", () => {
    vi.spyOn(console, "warn").mockImplementation(() => {});
    const state: GaoAlertState = {
      queue: [],
      current: dto("1"),
      isProcessing: true,
    };
    const next = gaoAlertReducer(state, remove(undefined));
    expect(next).toEqual(state);
    expect(next).not.toBe(state);
  });

  it("неизвестный action возвращает состояние как есть", () => {
    vi.spyOn(console, "warn").mockImplementation(() => {});
    const next = gaoAlertReducer(initialState, { type: 99 } as never);
    expect(next).toBe(initialState);
  });
});
