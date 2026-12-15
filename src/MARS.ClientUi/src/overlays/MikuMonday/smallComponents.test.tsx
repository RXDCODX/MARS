import { fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: ReactNode }) => <div>{children}</div>,
}));

vi.mock("framer-motion", () => ({
  motion: {
    div: (properties: Record<string, unknown>) => (
      <div>
        {properties.children as ReactNode}
        <button
          type="button"
          onClick={() =>
            (properties.onAnimationComplete as (() => void) | undefined)?.()
          }
        >
          animation-complete
        </button>
      </div>
    ),
  },
}));

import MarqueeTrackTitle from "./components/MarqueeTrackTitle";
import RoulettePointer from "./components/RoulettePointer";
import PrizeItem from "./PrizeItem";

describe("PrizeItem", () => {
  it("с обложкой показывает img и обычный подзаголовок", () => {
    render(
      <PrizeItem
        prize={
          {
            id: "1",
            image: "https://example.com/c.png",
            text: "Song A",
          } as never
        }
      />
    );
    expect(screen.getByTestId("miku-prize-item")).toBeTruthy();
    expect(screen.getByAltText("Song A")).toBeTruthy();
    expect(screen.getByText("Мику улыбается этому треку")).toBeTruthy();
  });

  it("placeholder показывает заглушку и текст ожидания", () => {
    render(
      <PrizeItem
        prize={
          {
            id: "2",
            image: "https://example.com/c.png",
            text: "Song B",
            isPlaceholder: true,
          } as never
        }
      />
    );
    expect(screen.queryByAltText("Song B")).toBeNull();
    expect(screen.getByText("Место ждёт следующего героя")).toBeTruthy();
  });

  it("без обложки показывает «Нет обложки»", () => {
    render(
      <PrizeItem prize={{ id: "3", image: "", text: "Song C" } as never} />
    );
    expect(screen.getByText("Нет обложки")).toBeTruthy();
  });
});

describe("RoulettePointer", () => {
  it("видимый указатель рендерится с высотой", () => {
    const { container } = render(
      <RoulettePointer visible={true} pointerHeight={160} />
    );
    expect(container.innerHTML).toContain("160px");
  });

  it("невидимый — null", () => {
    const { container } = render(
      <RoulettePointer visible={false} pointerHeight={160} />
    );
    expect(container.innerHTML).toBe("");
  });
});

describe("MarqueeTrackTitle", () => {
  it("рендерит текст и переживает onAnimationComplete", () => {
    render(<MarqueeTrackTitle text="My Track" className="cls" />);
    expect(screen.getByText("My Track")).toBeTruthy();
    fireEvent.click(screen.getByText("animation-complete"));
    expect(screen.getByText("My Track")).toBeTruthy();
  });
});
