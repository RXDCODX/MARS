/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import ButtonGroup from "./index";

describe("ButtonGroup", () => {
  it("renders all children in a single flex row", () => {
    const { container } = render(
      <ButtonGroup>
        <button type="button">Один</button>
        <button type="button">Два</button>
      </ButtonGroup>
    );

    expect(screen.getAllByRole("button")).toHaveLength(2);
    expect(container.querySelector(".ant-flex")).toBeTruthy();
  });

  it("forwards the caller class name", () => {
    const { container } = render(
      <ButtonGroup className="toolbar-group">
        <button type="button">Один</button>
      </ButtonGroup>
    );

    expect(container.querySelector(".toolbar-group")).toBeTruthy();
  });
});
