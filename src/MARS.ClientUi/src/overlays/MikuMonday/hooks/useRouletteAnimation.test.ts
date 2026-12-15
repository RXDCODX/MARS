import { renderHook } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { useRouletteAnimation } from "./useRouletteAnimation";

describe("useRouletteAnimation", () => {
  it("инициализируется", () => {
    const { result } = renderHook(() =>
      useRouletteAnimation({
        rouletteGroups: [],
        shouldSkipAvailableTracksUpdate: false,
        decrementAvailableTrack: vi.fn(),
        showToast: vi.fn(),
        onComplete: vi.fn(),
      })
    );
    expect(result.current.rouletteStart).toBe(false);
    expect(result.current.rouletteOpacities).toEqual([]);
  });
});
