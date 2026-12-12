/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import InputGroup from "./index";

describe("InputGroup", () => {
  it("glues the inputs into one compact group", () => {
    const { container } = render(
      <InputGroup>
        <input placeholder="Слева" />
        <input placeholder="Справа" />
      </InputGroup>
    );

    expect(screen.getAllByRole("textbox")).toHaveLength(2);
    expect(container.querySelector(".ant-input-group-compact")).toBeTruthy();
  });

  it("forwards the caller class name to the group wrapper", () => {
    const { container } = render(
      <InputGroup className="search-row">
        <input placeholder="Запрос" />
      </InputGroup>
    );

    expect(container.querySelector(".search-row")).toBeTruthy();
    expect(container.querySelector(".ant-input-group")).toBeTruthy();
  });
});
