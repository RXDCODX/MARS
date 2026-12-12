/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import Card from "./index";

describe("Card", () => {
  it("renders the title, extra content and body", () => {
    renderWithProviders(
      <Card title="Заголовок" extra={<button type="button">Ещё</button>}>
        <span>Содержимое</span>
      </Card>
    );

    expect(screen.getByText("Заголовок")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Ещё" })).toBeTruthy();
    expect(screen.getByText("Содержимое")).toBeTruthy();
  });

  it("uses the outlined surface by default", () => {
    const { container } = renderWithProviders(<Card>Тело</Card>);

    expect(container.querySelector(".ant-card-bordered")).toBeTruthy();
  });

  it("lets the caller override the variant", () => {
    const { container } = renderWithProviders(
      <Card variant="borderless">Тело</Card>
    );

    expect(container.querySelector(".ant-card-bordered")).toBeNull();
  });

  it("forwards the caller class name", () => {
    const { container } = renderWithProviders(<Card className="info-card" />);

    expect(container.querySelector(".info-card")).toBeTruthy();
  });
});
