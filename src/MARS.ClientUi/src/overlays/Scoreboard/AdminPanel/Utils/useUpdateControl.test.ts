import { act, renderHook } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { useUpdateControl } from "./useUpdateControl";

describe("useUpdateControl", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("startUpdate блокирует параллельные обновления", () => {
    const { result } = renderHook(() => useUpdateControl());
    expect(result.current.startUpdate("u1")).toBe(true);
    expect(result.current.startUpdate("u2")).toBe(false);
    expect(result.current.shouldIgnoreUpdate(Date.now())).toBe(true);
  });

  it("finishUpdate через 300мс снимает блокировку", () => {
    vi.useFakeTimers();
    const { result } = renderHook(() => useUpdateControl());
    result.current.startUpdate("u1");
    act(() => result.current.finishUpdate("u1"));
    act(() => {
      vi.advanceTimersByTime(300);
    });
    expect(result.current.startUpdate()).toBe(true);
  });

  it("shouldIgnoreUpdate давнее обновление не игнорирует, свежее игнорирует", () => {
    const { result } = renderHook(() => useUpdateControl());
    expect(result.current.shouldIgnoreUpdate(Date.now() - 5000)).toBe(false);
    result.current.startUpdate();
    // сразу после startUpdate идёт ветка isUpdating
    expect(result.current.shouldIgnoreUpdate(Date.now())).toBe(true);
  });

  it("generateUpdateId даёт уникальный префикс", () => {
    const { result } = renderHook(() => useUpdateControl());
    const a = result.current.generateUpdateId();
    const b = result.current.generateUpdateId();
    expect(a.startsWith("update_")).toBe(true);
    expect(a).not.toBe(b);
  });
});
