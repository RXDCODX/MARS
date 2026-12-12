/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import Button from "./index";

describe("Button", () => {
  it("renders a primary button by default", () => {
    renderWithProviders(<Button>Отправить</Button>);

    const button = screen.getByRole("button", { name: "Отправить" });

    expect(button.className).toContain("ant-btn-primary");
  });

  it("maps outline variants to the outlined antd variant", () => {
    renderWithProviders(<Button variant="outline-primary">Рамка</Button>);

    const button = screen.getByRole("button", { name: "Рамка" });

    expect(button.className).toContain("ant-btn-default");
    expect(button.className).toContain("ant-btn-variant-outlined");
    expect(button.className).not.toContain("ant-btn-primary");
  });

  it("maps the local size names to antd sizes", () => {
    const { rerender } = renderWithProviders(<Button size="sm">Малый</Button>);

    expect(screen.getByRole("button", { name: "Малый" }).className).toContain(
      "ant-btn-sm"
    );

    rerender(<Button size="lg">Большой</Button>);

    expect(screen.getByRole("button", { name: "Большой" }).className).toContain(
      "ant-btn-lg"
    );
  });

  it("marks the danger variant as dangerous", () => {
    renderWithProviders(<Button variant="danger">Удалить</Button>);

    expect(screen.getByRole("button", { name: "Удалить" }).className).toContain(
      "ant-btn-dangerous"
    );
  });

  it("renders the secondary and ghost variants as ghost buttons", () => {
    const { rerender } = renderWithProviders(
      <Button variant="secondary">Вторичная</Button>
    );

    expect(
      screen.getByRole("button", { name: "Вторичная" }).className
    ).toContain("ant-btn-background-ghost");

    rerender(<Button variant="ghost">Призрачная</Button>);

    expect(
      screen.getByRole("button", { name: "Призрачная" }).className
    ).toContain("ant-btn-background-ghost");
  });

  it("calls onClick and honours disabled", async () => {
    const onClick = vi.fn();
    const user = userEvent.setup();
    const { rerender } = renderWithProviders(
      <Button onClick={onClick}>Нажать</Button>
    );

    await user.click(screen.getByRole("button", { name: "Нажать" }));
    expect(onClick).toHaveBeenCalledTimes(1);

    rerender(
      <Button onClick={onClick} disabled>
        Нажать
      </Button>
    );
    await user.click(screen.getByRole("button", { name: "Нажать" }));
    expect(onClick).toHaveBeenCalledTimes(1);
  });

  it("forwards the caller class name", () => {
    renderWithProviders(<Button className="toolbar-button">Меню</Button>);

    expect(screen.getByRole("button", { name: "Меню" }).className).toContain(
      "toolbar-button"
    );
  });
});
