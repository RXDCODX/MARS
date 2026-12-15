import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("./store/useScoreboardHub", () => ({
  useScoreboardHub: vi.fn(),
}));

vi.mock("@/components/ThemeToggle", () => ({
  default: () => null,
}));

import { Providers } from "@/tests/renderWithProviders";

import AdminPanel from "./AdminPanel";
import { useScoreboardStore } from "./store/scoreboardStore";

const renderPanel = () =>
  render(
    <Providers>
      <MemoryRouter initialEntries={["/scoreboard-admin/panel"]}>
        <Routes>
          <Route path="/scoreboard-admin/panel" element={<AdminPanel />} />
          <Route
            path="/scoreboard-admin"
            element={<div>scoreboard-admin-marker</div>}
          />
        </Routes>
      </MemoryRouter>
    </Providers>
  );

describe("Scoreboard AdminPanel", () => {
  beforeEach(() => {
    useScoreboardStore.setState({
      player1: {
        name: "Alpha",
        sponsor: "",
        score: 2,
        tag: "",
        flag: "ru",
        final: "none",
        _lastEdit: 0,
        _receivedAt: 0,
      },
      player2: {
        name: "Beta",
        sponsor: "",
        score: 1,
        tag: "",
        flag: "jp",
        final: "none",
        _lastEdit: 0,
        _receivedAt: 0,
      },
      _connection: null,
    } as never);
  });

  it("рендерит заголовок и карточки, кнопки меняют и сбрасывают игроков", () => {
    renderPanel();
    expect(screen.getByText("Админ панель скорборда")).toBeTruthy();
    expect(screen.getByText("Meta Panel")).toBeTruthy();

    fireEvent.click(screen.getByTitle("Поменять игроков местами"));
    expect(useScoreboardStore.getState().player1.name).toBe("Beta");

    fireEvent.click(screen.getByTitle("Поменять имена"));
    expect(useScoreboardStore.getState().player1.name).toBe("Alpha");

    fireEvent.click(screen.getByTitle("Сбросить всё"));
    expect(useScoreboardStore.getState().player1.name).toBe("RXDCODX");
  });

  it("на узкой ширине уходит на /scoreboard-admin", () => {
    Object.defineProperty(window, "innerWidth", {
      value: 500,
      configurable: true,
    });
    try {
      renderPanel();
      expect(screen.getByText("scoreboard-admin-marker")).toBeTruthy();
    } finally {
      Object.defineProperty(window, "innerWidth", {
        value: 1024,
        configurable: true,
      });
    }
  });
});