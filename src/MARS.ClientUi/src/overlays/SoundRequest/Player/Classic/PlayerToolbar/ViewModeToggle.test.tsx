import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import {
  StreamerConsoleViewMode,
  usePlayerStore,
} from "../../stores/usePlayerStore";
import { ViewModeToggle } from "./ViewModeToggle";

describe("ViewModeToggle", () => {
  beforeEach(() => {
    usePlayerStore.setState({ viewMode: StreamerConsoleViewMode.Default });
  });

  it("показывает текущий режим и циклически переключает по клику", () => {
    render(<ViewModeToggle />);
    expect(screen.getByText("Обычный")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-view-mode-toggle"));
    expect(usePlayerStore.getState().viewMode).toBe(
      StreamerConsoleViewMode.WithHistory
    );
    expect(screen.getByText("Общий")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-view-mode-toggle"));
    expect(usePlayerStore.getState().viewMode).toBe(
      StreamerConsoleViewMode.Reversed
    );
    expect(screen.getByText("История↓")).toBeTruthy();
  });
});
