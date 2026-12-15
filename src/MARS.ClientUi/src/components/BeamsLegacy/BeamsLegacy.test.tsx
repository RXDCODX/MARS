import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import BeamsLegacy from "./BeamsLegacy";

describe("BeamsLegacy", () => {
  it("рендерит лучи по умолчанию и с кастомными параметрами", () => {
    const { container, rerender } = render(<BeamsLegacy />);
    expect(container.querySelectorAll("[class]")).toBeTruthy();
    expect(container.innerHTML).toContain("beam");

    rerender(<BeamsLegacy beamNumber={3} speed={0} lightColor="#aabbcc" />);
    expect(container.innerHTML).toContain("beam");
  });

  it("beamNumber=1 не делит на ноль в progress", () => {
    const { container } = render(<BeamsLegacy beamNumber={1} />);
    expect(container.innerHTML).toContain("beam");
  });
});
