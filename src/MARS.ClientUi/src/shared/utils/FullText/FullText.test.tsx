import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { FullText } from "./FullText";

describe("FullText", () => {
  it("рендерит дочерние элементы", () => {
    const { container } = render(<FullText>text</FullText>);
    expect(container.textContent).toBe("text");
  });
});
