import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router-dom";
import { describe, expect, it } from "vitest";

import DocsPage from "./DocsPage";

const renderPage = () =>
  renderToStaticMarkup(
    createElement(MemoryRouter, undefined, createElement(DocsPage))
  );

describe("DocsPage", () => {
  it("renders every documentation tab as an accessible tab", () => {
    const html = renderPage();

    expect(html).toContain('role="tablist"');
    expect(html).toContain('aria-orientation="vertical"');
    expect(html.match(/role="tab"/g)).toHaveLength(4);
  });

  it("marks the first tab selected and renders its panel", () => {
    const html = renderPage();

    expect(html).toContain('id="docs-tab-getting-started"');
    expect(html).toContain('aria-selected="true"');
    expect(html).toContain('role="tabpanel"');
    expect(html).toContain("Быстрый старт");
  });

  it("lists the documented OBS components in the markup", () => {
    const html = renderPage();

    // Первая вкладка активна, поэтому карточки компонентов рендерятся только
    // после переключения; проверяем, что навигация по ним присутствует.
    expect(html).toContain("OBS Компоненты");
    expect(html).toContain("API Документация");
  });
});
