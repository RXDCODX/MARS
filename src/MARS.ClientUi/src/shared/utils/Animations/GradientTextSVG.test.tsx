import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import GradientTextSVG from "./GradientTextSVG";

describe("GradientTextSVG", () => {
  it.each(["very-slow", "slow", "normal", "fast", "very-fast"] as const)(
    "рендерит SVG-вариант для скорости %s",
    speed => {
      const { container, unmount } = render(
        <GradientTextSVG
          text="Hello"
          speed={speed}
          colors={["#111111", "#eeeeee"]}
        />
      );
      expect(screen.getByLabelText("Hello")).toBeTruthy();
      expect(container.querySelectorAll("stop")).toHaveLength(2);
      unmount();
    }
  );

  it("без обводки рендерит span с градиентом", () => {
    render(
      <GradientTextSVG
        text="Plain"
        speed="fast"
        stroke={{ enabled: false }}
        colors={["#ff0000", "#00ff00"]}
      />
    );
    const el = screen.getByLabelText("Plain");
    expect(el.tagName).toBe("SPAN");
    expect((el as HTMLElement).style.animation).toContain("8s");
  });
});
