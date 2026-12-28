import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { describe, expect, it, vi } from "vitest";

import MobileNavigation from "./MobileNavigation";

const renderNav = (onLinkClick = vi.fn()) =>
  render(
    <MemoryRouter>
      <MobileNavigation
        isActive={path => path === "/commands"}
        onLinkClick={onLinkClick}
      />
    </MemoryRouter>
  );

describe("MobileNavigation", () => {
  it("разворачивает и сворачивает секции аккордеона", () => {
    renderNav();
    const siteButton = screen.getByRole("button", { name: /Страницы сайта/ });
    expect(siteButton.getAttribute("aria-expanded")).toBe("false");

    fireEvent.click(siteButton);
    expect(siteButton.getAttribute("aria-expanded")).toBe("true");
    expect(screen.getByText("Команды")).toBeTruthy();

    fireEvent.click(siteButton);
    expect(siteButton.getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByText("Команды")).toBeNull();
  });

  it("открытие другой секции закрывает предыдущую, ссылки зовут onLinkClick", () => {
    const onLinkClick = vi.fn();
    renderNav(onLinkClick);

    fireEvent.click(screen.getByRole("button", { name: /Страницы сайта/ }));
    fireEvent.click(screen.getByRole("button", { name: /OBS Компоненты/ }));
    expect(screen.queryByText("Команды")).toBeNull();

    const link = screen.getByText("Pyro Alerts");
    fireEvent.click(link);
    expect(onLinkClick).toHaveBeenCalledTimes(1);
  });

  it("активная ссылка помечена aria-current", () => {
    renderNav();
    fireEvent.click(screen.getByRole("button", { name: /Страницы сайта/ }));
    const link = screen.getByText("Команды");
    expect(link.getAttribute("aria-current")).toBe("page");
  });

  it("содержит ссылку Discord в разделе управления", () => {
    renderNav();
    fireEvent.click(screen.getByRole("button", { name: /Управление/ }));
    const link = screen.getByText("Discord");
    expect(link.getAttribute("href")).toBe("/discord");
  });
});
