/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import Stack from "./index";

describe("Stack", () => {
  it("lays children out horizontally and centres them by default", () => {
    const { container } = render(
      <Stack>
        <span>Первый</span>
        <span>Второй</span>
      </Stack>
    );

    const stack = container.firstElementChild as HTMLElement;

    expect(stack.className).toContain("ant-flex");
    expect(stack.className).not.toContain("ant-flex-vertical");
    expect(stack.className).toContain("ant-flex-align-center");
    expect(stack).toHaveStyle({ gap: "8px" });
    expect(screen.getByText("Первый")).toBeTruthy();
    expect(screen.getByText("Второй")).toBeTruthy();
  });

  it("stacks vertically with the requested gap", () => {
    const { container } = render(
      <Stack direction="vertical" gap={16} className="form-stack">
        <span>Поле</span>
      </Stack>
    );

    const stack = container.firstElementChild as HTMLElement;

    expect(stack.className).toContain("ant-flex-vertical");
    expect(stack.className).toContain("form-stack");
    expect(stack).toHaveStyle({ gap: "16px" });
  });
});
