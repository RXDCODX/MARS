/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import Spinner from "./index";

describe("Spinner", () => {
  it("maps the local size names to antd spin sizes", () => {
    const { container, rerender } = render(<Spinner size="sm" />);

    expect(container.querySelector(".ant-spin-sm")).toBeTruthy();

    rerender(<Spinner size="lg" />);

    expect(container.querySelector(".ant-spin-lg")).toBeTruthy();
  });

  it("defaults to the medium size", () => {
    const { container } = render(<Spinner />);

    const spinner = container.querySelector(".ant-spin");

    expect(spinner).toBeTruthy();
    expect(spinner?.className).not.toContain("ant-spin-sm");
    expect(spinner?.className).not.toContain("ant-spin-lg");
  });

  it("forwards the caller class name", () => {
    const { container } = render(<Spinner className="page-spinner" />);

    expect(container.querySelector(".page-spinner")).toBeTruthy();
  });
});
