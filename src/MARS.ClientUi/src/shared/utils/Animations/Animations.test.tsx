import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

const prefetchState = vi.hoisted(() => ({
  current: { isLoading: false, loaded: 0, total: 0, errors: [] as Error[] },
}));

vi.mock("@/routes/hooks/usePrefetchRoutes", () => ({
  usePrefetchRoutes: () => prefetchState.current,
}));

import { PrefetchStatus } from "@/components/dev/PrefetchStatus";

import AnimatedGradientBackground from "./AnimatedGradientBackground";
import GradientText from "./GradientText";

describe("GradientText", () => {
  it.each(["very-slow", "slow", "normal", "fast", "very-fast"] as const)(
    "рендерит текст для скорости %s",
    speed => {
      const { unmount } = render(
        <GradientText
          text="Glow"
          speed={speed}
          colors={["#111111", "#eeeeee"]}
        />
      );
      expect(screen.getByText("Glow")).toBeTruthy();
      unmount();
    }
  );

  it("children и тень", () => {
    render(
      <GradientText
        speed="fast"
        shadow={{
          enabled: true,
          color: "rgba(0,0,0,0.5)",
          blur: 6,
          offsetX: 3,
          offsetY: 4,
        }}
      >
        Inner
      </GradientText>
    );
    expect(screen.getByText("Inner")).toBeTruthy();
  });

  it("без текста и детей рендерит пустой span", () => {
    const { container } = render(<GradientText />);
    expect(container.querySelector("span")).toBeTruthy();
  });
});

describe("AnimatedGradientBackground", () => {
  it("рендерит детей с градиентом и убирает стиль при unmount", () => {
    const { container, unmount } = render(
      <AnimatedGradientBackground
        colors={["#111111", "#222222"]}
        duration={9}
        gradientAngle={45}
      >
        <span>inside</span>
      </AnimatedGradientBackground>
    );
    expect(screen.getByText("inside")).toBeTruthy();
    expect(container.innerHTML).toContain("linear-gradient(45deg");
    expect(
      [...document.head.querySelectorAll("style")].some(s =>
        s.textContent?.includes("@keyframes gradient")
      )
    ).toBe(true);

    unmount();
    expect(
      [...document.head.querySelectorAll("style")].some(s =>
        s.textContent?.includes("@keyframes gradient")
      )
    ).toBe(false);
  });
});

describe("PrefetchStatus", () => {
  it("показывает прогресс, спиннер и ошибки", () => {
    prefetchState.current = {
      isLoading: true,
      loaded: 3,
      total: 10,
      errors: [new Error("chunk1"), new Error("chunk2")],
    };
    render(<PrefetchStatus />);
    expect(screen.getByText("Prefetch Status")).toBeTruthy();
    expect(screen.getByText("3 / 10 loaded (30%)")).toBeTruthy();
    expect(screen.getByText("2 errors")).toBeTruthy();
    expect(screen.getByText("chunk1")).toBeTruthy();
  });

  it("без ошибок и с одной ошибкой (единственное число)", () => {
    prefetchState.current = {
      isLoading: false,
      loaded: 5,
      total: 5,
      errors: [new Error("only")],
    };
    render(<PrefetchStatus />);
    expect(screen.getByText("5 / 5 loaded (100%)")).toBeTruthy();
    expect(screen.getByText("1 error")).toBeTruthy();
  });
});
