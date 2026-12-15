import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { CustomMarquee } from "./CustomMarquee";

describe("CustomMarquee", () => {
  it("при нулевой ширине рендерит одну копию и реагирует на hover", () => {
    const { container } = render(<CustomMarquee>Бегущая строка</CustomMarquee>);
    expect(screen.getAllByText("Бегущая строка")).toHaveLength(1);

    const box = container.firstElementChild as HTMLElement;
    fireEvent.mouseEnter(box);
    fireEvent.mouseLeave(box);
    expect(screen.getAllByText("Бегущая строка")).toHaveLength(1);
  });

  it("при ненулевой ширине рендерит две копии, trailing gaps и паузит по hover", () => {
    const original = Object.getOwnPropertyDescriptor(
      HTMLElement.prototype,
      "scrollWidth"
    );
    Object.defineProperty(HTMLElement.prototype, "scrollWidth", {
      configurable: true,
      get: () => 500,
    });

    try {
      const { container } = render(
        <CustomMarquee speed={100} gap={40} trailingGapCount={2} pauseOnHover>
          Трек
        </CustomMarquee>
      );

      // Две копии контента после измерения ширины в эффекте.
      expect(screen.getAllByText("Трек")).toHaveLength(2);

      const box = container.firstElementChild as HTMLElement;
      expect(box.style.getPropertyValue("--marquee-duration")).toBe("5.4s");
      expect(box.style.getPropertyValue("--marquee-paused")).toBe("running");

      fireEvent.mouseEnter(box);
      expect(box.style.getPropertyValue("--marquee-paused")).toBe("paused");

      fireEvent.mouseLeave(box);
      expect(box.style.getPropertyValue("--marquee-paused")).toBe("running");
    } finally {
      if (original) {
        Object.defineProperty(HTMLElement.prototype, "scrollWidth", original);
      } else {
        delete (HTMLElement.prototype as unknown as Record<string, unknown>)
          .scrollWidth;
      }
    }
  });
});
