import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

vi.mock("react-router-dom", () => ({
  Link: ({ children, to, ...properties }: any) =>
    createElement("a", { href: to, ...properties }, children),
  useLocation: () => ({ pathname: "/" }),
}));

vi.mock("@/routes/config", () => ({
  allRoutes: [
    { path: "/", name: "Главная", type: "site" },
    { path: "/commands", name: "Команды", type: "site" },
    { path: "/activity", name: "Бизнес-активности", type: "control panel" },
    { path: "/pyroalerts", name: "Pyro Alerts", type: "obs" },
    { path: "/chath", name: "Горизонтальный чат", type: "obs" },
  ],
  externalRoutes: [
    {
      path: "/storage-ui/index.html",
      name: "MediaStorage UI",
      href: "/storage-ui/index.html",
      type: "external",
    },
    {
      path: "/swagger",
      name: "Swagger UI",
      href: "/swagger",
      type: "external",
    },
  ],
  RouteConfig: {},
  ExternalRouteConfig: {},
}));

vi.mock("@/components/ReactBitsBackgroundsLegacy/registry", () => ({
  reactBitsBackgroundComponentRegistry: {
    GridMotion: () => null,
  },
}));

describe("RoutesPage", () => {
  it("renders without crashing", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));
    expect(markup).toBeTruthy();
    expect(markup.length).toBeGreaterThan(0);
  });

  it("contains page title", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));
    expect(markup).toContain("Все маршруты");
  });

  it("has data-testid for routes page", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));
    expect(markup).toContain('data-testid="routes-page"');
  });

  it("has filter tabs", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));
    expect(markup).toContain('data-testid="filter-tabs"');
    expect(markup).toContain('data-testid="filter-tab-all"');
  });

  it("has search input", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));
    expect(markup).toContain('data-testid="search-input"');
  });

  it("displays route cards", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));
    expect(markup).toContain("Главная");
    expect(markup).toContain("Панель управления");
    expect(markup).toContain("Pyro Alerts");
  });

  it("shows type labels", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));
    expect(markup).toContain("Страницы сайта");
    expect(markup).toContain("OBS Компоненты");
    expect(markup).toContain("Панель управления");
  });

  it("shows the external routes group", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));

    expect(markup).toContain("Внешние страницы");
    expect(markup).toContain('data-testid="filter-tab-external"');
    expect(markup).toContain("MediaStorage UI");
    expect(markup).toContain("Swagger UI");
  });

  it("renders external routes as new-tab anchors instead of router links", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    const markup = renderToStaticMarkup(createElement(RoutesPage));

    expect(markup).toContain(
      'href="/storage-ui/index.html" target="_blank" rel="noopener noreferrer"'
    );
    expect(markup).toContain('data-testid="route-card-storage-ui-index.html"');
    expect(markup).toContain('href="/swagger" target="_blank"');
    expect(markup).toContain("↗");
  });

  it("фильтр по типу оставляет только маршруты типа", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    render(
      <Providers>
        <RoutesPage />
      </Providers>
    );
    expect(screen.getByText("Главная")).toBeTruthy();

    fireEvent.click(screen.getByTestId("filter-tab-obs"));
    expect(screen.queryByText("Главная")).toBeNull();
    expect(screen.getByText("Pyro Alerts")).toBeTruthy();
  });

  it("поиск фильтрует по названию и показывает пустое состояние", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    render(
      <Providers>
        <RoutesPage />
      </Providers>
    );
    const search = screen.getByTestId("search-input");
    const input =
      search.tagName === "INPUT" ? search : search.querySelector("input");

    fireEvent.change(input!, { target: { value: "коман" } });
    expect(screen.getByText("Команды")).toBeTruthy();
    expect(screen.queryByText("Главная")).toBeNull();

    fireEvent.change(input!, { target: { value: "неттакого123" } });
    expect(screen.getByText("Маршруты не найдены")).toBeTruthy();
  });
});

describe("RoutesPage: метка «Новый»", () => {
  const allPaths = [
    "/",
    "/commands",
    "/activity",
    "/pyroalerts",
    "/chath",
    "/storage-ui/index.html",
    "/swagger",
  ];

  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(cleanup);

  it("marks every never-opened route except the current one", async () => {
    const { default: RoutesPage } = await import("./RoutesPage");
    render(createElement(RoutesPage));

    expect(screen.getAllByTestId("route-new-badge")).toHaveLength(6);
    const rootCard = screen.getByTestId("route-card-");
    expect(
      rootCard.querySelector('[data-testid="route-new-badge"]')
    ).toBeNull();
    const commandsCard = screen.getByTestId("route-card-commands");
    expect(
      commandsCard.querySelector('[data-testid="route-new-badge"]')
    ).not.toBeNull();
  });

  it("does not mark routes that were already opened", async () => {
    localStorage.setItem("mars.visitedRoutes", JSON.stringify(allPaths));
    const { default: RoutesPage } = await import("./RoutesPage");
    render(createElement(RoutesPage));

    expect(screen.queryAllByTestId("route-new-badge")).toHaveLength(0);
  });

  it("removes the badge from an external route after opening it", async () => {
    localStorage.setItem(
      "mars.visitedRoutes",
      JSON.stringify(allPaths.filter(path => path !== "/swagger"))
    );
    const { default: RoutesPage } = await import("./RoutesPage");
    const { container } = render(createElement(RoutesPage));

    expect(screen.getAllByTestId("route-new-badge")).toHaveLength(1);
    const link = container.querySelector(
      '[data-testid="route-card-swagger"]'
    ) as HTMLAnchorElement;
    fireEvent.click(link);

    expect(screen.queryAllByTestId("route-new-badge")).toHaveLength(0);
    expect(localStorage.getItem("mars.visitedRoutes")).toContain("/swagger");
  });
});
