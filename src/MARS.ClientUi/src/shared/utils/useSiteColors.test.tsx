/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { renderHook } from "@testing-library/react";
import type { ReactNode } from "react";
import { createElement } from "react";
import { afterEach, describe, expect, it } from "vitest";

import { ThemeProvider } from "@/contexts/ThemeContext";

import { useSiteColors } from "./useSiteColors";

const wrapper = ({ children }: { children: ReactNode }) =>
  createElement(ThemeProvider, undefined, children);

const resetTheme = () => {
  localStorage.clear();
  delete document.documentElement.dataset.bsTheme;
  delete document.body.dataset.theme;
};

afterEach(() => {
  resetTheme();
});

describe("useSiteColors", () => {
  it("exposes css variable references for every palette group", () => {
    const { result } = renderHook(() => useSiteColors(), { wrapper });

    expect(result.current.text.primary).toBe("var(--site-text-primary)");
    expect(result.current.text.danger).toBe("var(--site-text-danger)");
    expect(result.current.background.card).toBe("var(--site-bg-card)");
    expect(result.current.border.accent).toBe("var(--site-border-accent)");
    expect(result.current.shadow.heavy).toBe("var(--site-shadow-heavy)");
    expect(result.current.hover.background).toBe("var(--site-hover-bg)");
    expect(result.current.focus.ring).toBe("var(--site-focus-ring)");
    expect(result.current.scrollbar.thumb).toBe("var(--site-scrollbar-thumb)");
  });

  it("builds style objects from a group and a type", () => {
    const { result } = renderHook(() => useSiteColors(), { wrapper });

    expect(result.current.utils.getTextStyle("warning")).toEqual({
      color: "var(--site-text-warning)",
    });
    expect(result.current.utils.getBackgroundStyle("info")).toEqual({
      backgroundColor: "var(--site-bg-info)",
    });
    expect(result.current.utils.getBorderStyle("success")).toEqual({
      borderColor: "var(--site-border-success)",
    });
    expect(result.current.utils.getShadowStyle("inset")).toEqual({
      boxShadow: "var(--site-shadow-inset)",
    });
  });

  it("returns the card style from the shared tokens", () => {
    const { result } = renderHook(() => useSiteColors(), { wrapper });

    expect(result.current.utils.getCardStyle()).toEqual({
      backgroundColor: "var(--site-bg-card)",
      borderColor: "var(--site-border-primary)",
      boxShadow: "var(--site-shadow-light)",
    });
  });

  it("defaults the button style to primary and accepts a variant", () => {
    const { result } = renderHook(() => useSiteColors(), { wrapper });

    expect(result.current.utils.getButtonStyle()).toEqual({
      backgroundColor: "var(--site-bg-primary)",
      color: "var(--site-text-light)",
      borderColor: "var(--site-border-primary)",
      boxShadow: "var(--site-shadow-light)",
    });

    expect(result.current.utils.getButtonStyle("danger")).toEqual({
      backgroundColor: "var(--site-bg-danger)",
      color: "var(--site-text-light)",
      borderColor: "var(--site-border-danger)",
      boxShadow: "var(--site-shadow-light)",
    });
  });

  it("reports the resolved theme from the theme provider", () => {
    localStorage.setItem("theme", "dark");

    const { result } = renderHook(() => useSiteColors(), { wrapper });

    expect(result.current.theme).toBe("dark");
  });
});
