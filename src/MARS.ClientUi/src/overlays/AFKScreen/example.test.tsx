import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

vi.mock("./AFKScreen", () => ({
  default: () => <div data-testid="afk-screen" />,
}));

import AFKScreenExample from "./example";

describe("AFKScreenExample", () => {
  it("рендерит полноэкранную обёртку с AFKScreen", () => {
    render(<AFKScreenExample />);
    expect(screen.getByTestId("afk-screen")).toBeTruthy();
  });
});
