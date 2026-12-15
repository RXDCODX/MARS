import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

vi.mock("@/routes/hooks/usePrefetchRoutes", () => ({
  usePrefetchRoutes: () => ({
    isLoading: false,
    loaded: 0,
    total: 0,
    errors: [],
  }),
}));

vi.mock("@/routes/Routes", () => ({
  default: () => <div data-testid="app-routes">routes-stub</div>,
}));

import App from "./App";

describe("App", () => {
  it("рендерит Routes внутри провайдеров темы", () => {
    render(<App />);
    expect(screen.getByTestId("app-routes")).toBeTruthy();
    expect(screen.getByText("routes-stub")).toBeTruthy();
  });
});
