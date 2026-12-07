import { createElement } from "react";
import { describe, expect, it, vi } from "vitest";

import { renderToStaticMarkupWithProviders } from "@/tests/renderWithProviders";

vi.mock("@/components/ThemeToggle", () => ({
  default: () => null,
}));

vi.mock("react-router-dom", () => ({
  Link: ({ children, to, ...properties }: any) =>
    createElement("a", { href: to, ...properties }, children),
  useLocation: () => ({ pathname: "/" }),
}));

vi.mock("lucide-react", () => ({
  ChevronDown: ({ size, className, ...properties }: any) =>
    createElement("svg", { width: size, className, ...properties }),
  Monitor: ({ size, className, ...properties }: any) =>
    createElement("svg", { width: size, className, ...properties }),
  FolderOpen: ({ size, className, ...properties }: any) =>
    createElement("svg", { width: size, className, ...properties }),
}));

describe("Header", () => {
  it("renders without crashing", async () => {
    const { default: Header } = await import("./Header");
    const markup = renderToStaticMarkupWithProviders(createElement(Header));
    expect(markup).toBeTruthy();
    expect(markup.length).toBeGreaterThan(0);
  });

  it("contains MARS logo text", async () => {
    const { default: Header } = await import("./Header");
    const markup = renderToStaticMarkupWithProviders(createElement(Header));
    expect(markup).toContain("MARS");
  });

  it("has navbar data-testid", async () => {
    const { default: Header } = await import("./Header");
    const markup = renderToStaticMarkupWithProviders(createElement(Header));
    expect(markup).toContain('data-testid="navbar"');
  });

  it("has logo data-testid", async () => {
    const { default: Header } = await import("./Header");
    const markup = renderToStaticMarkupWithProviders(createElement(Header));
    expect(markup).toContain('data-testid="nav-logo"');
  });

  it("has dropdown containers with data-testid", async () => {
    const { default: Header } = await import("./Header");
    const markup = renderToStaticMarkupWithProviders(createElement(Header));
    expect(markup).toContain('data-testid="nav-dropdown-site"');
    expect(markup).toContain('data-testid="nav-dropdown-obs"');
    expect(markup).toContain('data-testid="nav-dropdown-swagger"');
  });

  it("has external link buttons", async () => {
    const { default: Header } = await import("./Header");
    const markup = renderToStaticMarkupWithProviders(createElement(Header));
    expect(markup).toContain('data-testid="nav-link-mediastorage"');
    expect(markup).toContain('href="/storage-ui/index.html"');
    // Кнопка /static убрана из сервисного блока: тест должен ловить её возврат.
    expect(markup).not.toContain('data-testid="nav-link-static"');
    expect(markup).not.toContain('href="/static"');
  });

  it("has mobile toggle button", async () => {
    const { default: Header } = await import("./Header");
    const markup = renderToStaticMarkupWithProviders(createElement(Header));
    expect(markup).toContain('data-testid="nav-mobile-toggle"');
  });
});
