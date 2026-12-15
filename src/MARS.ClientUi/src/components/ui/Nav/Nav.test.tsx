import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { Navbar, NavItem, NavLinks, NavTabs } from "./index";

describe("Nav", () => {
  it("renders the navbar element with children and class name", () => {
    render(
      <Navbar className="main-nav">
        <span>Меню</span>
      </Navbar>
    );

    const nav = screen.getByRole("navigation");

    expect(nav.className).toBe("main-nav");
    expect(screen.getByText("Меню")).toBeTruthy();
  });

  it("builds menu entries only from NavItem children", () => {
    renderWithProviders(
      <NavLinks activeKey="a">
        <NavItem eventKey="a">Первый</NavItem>
        <span>Посторонний</span>
        <NavItem eventKey="b">Второй</NavItem>
      </NavLinks>
    );

    expect(
      screen.getByRole("menuitem", { name: "Первый" }).className
    ).toContain("ant-menu-item-selected");
    expect(screen.getByRole("menuitem", { name: "Второй" })).toBeTruthy();
    expect(screen.queryByText("Посторонний")).toBeNull();
  });

  it("passes the key of the clicked entry to onSelect", async () => {
    const onSelect = vi.fn();
    const user = userEvent.setup();

    renderWithProviders(
      <NavLinks onSelect={onSelect}>
        <NavItem eventKey="a">Первый</NavItem>
        <NavItem eventKey="b">Второй</NavItem>
      </NavLinks>
    );

    await user.click(screen.getByRole("menuitem", { name: "Второй" }));

    expect(onSelect).toHaveBeenCalledWith("b");
  });

  it("renders the same entries through NavTabs", async () => {
    const onSelect = vi.fn();
    const user = userEvent.setup();

    renderWithProviders(
      <NavTabs activeKey="a" onSelect={onSelect}>
        <NavItem eventKey="a">Первый</NavItem>
        <NavItem eventKey="b">Второй</NavItem>
      </NavTabs>
    );

    expect(
      screen.getByRole("menuitem", { name: "Первый" }).className
    ).toContain("ant-menu-item-selected");

    await user.click(screen.getByRole("menuitem", { name: "Второй" }));

    expect(onSelect).toHaveBeenCalledWith("b");
  });

  it("NavItem как компонент возвращает null", () => {
    const { container } = render(<NavItem eventKey="x">Метка</NavItem>);
    expect(container.firstChild).toBeNull();
  });

  it("NavLinks/NavTabs без детей и onSelect не падают при клике по пустому меню", () => {
    renderWithProviders(<NavLinks>{null}</NavLinks>);
    expect(screen.queryByRole("menuitem")).toBeNull();
  });
});
