import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { describe, expect, it } from "vitest";

import AboutPage from "./AboutPage";

const renderPage = () =>
  render(
    <MemoryRouter>
      <AboutPage />
    </MemoryRouter>
  );

describe("AboutPage", () => {
  it("renders the page heading without crashing", () => {
    renderPage();

    expect(
      screen.getByRole("heading", {
        name: "О проекте MARS Client",
        level: 1,
      })
    ).toBeTruthy();
  });

  it("renders the main content sections", () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Наша миссия", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Наша команда", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "История развития", level: 2 })
    ).toBeTruthy();
  });
});
