import "@testing-library/jest-dom/vitest";

import { render } from "@testing-library/react";
import type { ReactNode } from "react";
import { createElement } from "react";
import { describe, expect, it, vi } from "vitest";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: unknown }) =>
    createElement("div", {}, children as ReactNode),
}));

import WaifuRoulettePrizeItem from "./WaifuRoulettePrizeItem";

describe("WaifuRoulettePrizeItem", () => {
  it("renders image and trimmed caption with the default l preset", () => {
    const { getByTestId, getByAltText, getByText } = render(
      createElement(WaifuRoulettePrizeItem, {
        image: "/a.jpg",
        text: "  Frog A  ",
      })
    );

    const figure = getByTestId("waifu-prize-item") as HTMLElement;
    expect(figure.style.width).toBe("205px");
    expect(figure.style.height).toBe("234px");
    expect(getByAltText("Frog A")).toBeTruthy();
    expect(getByText("Frog A")).toBeTruthy();
  });

  it("renders no caption for whitespace-only text", () => {
    const { getByTestId, queryByText } = render(
      createElement(WaifuRoulettePrizeItem, {
        image: "/a.jpg",
        text: "   ",
      })
    );

    expect(getByTestId("waifu-prize-item")).toBeTruthy();
    expect(
      getByTestId("waifu-prize-item").querySelector("figcaption")
    ).toBeNull();
    expect(queryByText("Frog A")).toBeNull();
  });

  it("renders image without any text prop", () => {
    const { container } = render(
      createElement(WaifuRoulettePrizeItem, { image: "/a.jpg" })
    );

    expect(container.querySelector("img")).toHaveAttribute("src", "/a.jpg");
    expect(container.querySelector("img")).toHaveAttribute("alt", "");
    expect(container.querySelector("figcaption")).toBeNull();
  });

  it("explicit width and height win over the preset", () => {
    const { getByTestId } = render(
      createElement(WaifuRoulettePrizeItem, {
        image: "/a.jpg",
        text: "A",
        size: "s",
        width: 999,
        height: 888,
      })
    );

    const figure = getByTestId("waifu-prize-item") as HTMLElement;
    expect(figure.style.width).toBe("999px");
    expect(figure.style.height).toBe("888px");
  });

  it("size preset is used when width and height are omitted", () => {
    const { getByTestId } = render(
      createElement(WaifuRoulettePrizeItem, {
        image: "/a.jpg",
        text: "A",
        size: "s",
      })
    );

    const figure = getByTestId("waifu-prize-item") as HTMLElement;
    expect(figure.style.width).toBe("140px");
    expect(figure.style.height).toBe("160px");
  });

  it("size=fill without explicit dimensions falls back to the l preset", () => {
    const { getByTestId } = render(
      createElement(WaifuRoulettePrizeItem, {
        image: "/a.jpg",
        text: "A",
        size: "fill",
      })
    );

    const figure = getByTestId("waifu-prize-item") as HTMLElement;
    expect(figure.style.width).toBe("205px");
    expect(figure.style.height).toBe("234px");
  });

  it("renders nothing without an image", () => {
    const { container } = render(
      createElement(WaifuRoulettePrizeItem, { image: "", text: "A" })
    );

    expect(container).toBeEmptyDOMElement();
  });
});
