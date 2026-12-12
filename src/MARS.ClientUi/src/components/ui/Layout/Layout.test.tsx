/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { Col, Container, Row } from "./index";

describe("Layout", () => {
  it("stacks container children in a full-width column", () => {
    const { container } = render(
      <Container className="page">
        <span>Первый</span>
        <span>Второй</span>
      </Container>
    );

    const root = container.firstElementChild as HTMLElement;

    expect(root.className).toContain("ant-flex-vertical");
    expect(root.className).toContain("page");
    expect(root).toHaveStyle({ width: "100%" });
    expect(screen.getByText("Первый")).toBeTruthy();
    expect(screen.getByText("Второй")).toBeTruthy();
  });

  it("wraps row children with the requested gap", () => {
    const { container } = render(
      <Row gap={24}>
        <span>Слева</span>
        <span>Справа</span>
      </Row>
    );

    const row = container.firstElementChild as HTMLElement;

    expect(row.className).toContain("ant-flex");
    expect(row).toHaveStyle({ gap: "24px" });
    expect(row).toHaveStyle({ flexWrap: "wrap" });
    expect(screen.getByText("Слева")).toBeTruthy();
  });

  it("derives the column width from a breakpoint prop", () => {
    const { container, rerender } = render(
      <Col sm={3}>
        <span>Четверть</span>
      </Col>
    );

    const column = container.firstElementChild as HTMLElement;

    expect(column.style.flexBasis).toBe("25%");
    expect(column.style.minWidth).toBe("0");
    expect(screen.getByText("Четверть")).toBeTruthy();

    rerender(
      <Col md={6}>
        <span>Половина</span>
      </Col>
    );

    expect((container.firstElementChild as HTMLElement).style.flexBasis).toBe(
      "50%"
    );
  });

  it("forwards the caller class name on columns", () => {
    const { container } = render(
      <Col className="content-column">
        <span>Тело</span>
      </Col>
    );

    expect(container.querySelector(".content-column")).toBeTruthy();
  });
});
