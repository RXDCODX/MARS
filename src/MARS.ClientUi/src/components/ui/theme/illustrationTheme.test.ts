import { renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import useIllustrationTheme from "./illustrationTheme";

describe("useIllustrationTheme", () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it("светлая тема даёт светлые токены и один алгоритм", () => {
    localStorage.setItem("theme", "light");
    const { result } = renderHook(() => useIllustrationTheme(), {
      wrapper: Providers,
    });
    const theme = result.current.theme as {
      algorithm: unknown[];
      token: Record<string, unknown>;
    };
    expect(theme.algorithm).toHaveLength(1);
    expect(theme.token.colorPrimary).toBe("#52C41A");
    expect(theme.token.colorBgBase).toBe("#FFF9F0");
    expect(theme.token.lineWidth).toBe(3);
  });

  it("тёмная тема даёт тёмные токены", () => {
    localStorage.setItem("theme", "dark");
    const { result } = renderHook(() => useIllustrationTheme(), {
      wrapper: Providers,
    });
    const theme = result.current.theme as {
      algorithm: unknown[];
      token: Record<string, unknown>;
    };
    expect(theme.algorithm).toHaveLength(1);
    expect(theme.token.colorBgBase).toBe("#141414");
    expect(theme.token.colorPrimary).toBe("#73d13d");
  });
});
