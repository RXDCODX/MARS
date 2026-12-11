import "@testing-library/jest-dom/vitest";

import { fireEvent, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { LAYOUT_ORDER } from "../Player/layouts";
import { SoundRequestLauncher } from "./Launcher";

const renderSoundRequestLauncher = () =>
  renderWithProviders(
    <MemoryRouter initialEntries={["/sr"]}>
      <SoundRequestLauncher />
    </MemoryRouter>
  );

describe("SoundRequestLauncher", () => {
  beforeEach(() => {
    window.history.replaceState(null, "", "/");
    window.localStorage.clear();
  });

  afterEach(() => {
    window.localStorage.clear();
  });

  it("показывает обе точки входа и колонку выбора темы", () => {
    renderSoundRequestLauncher();

    expect(screen.getByTestId("link-video-screen")).toBeInTheDocument();
    expect(screen.getByTestId("link-tracklist")).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { level: 1, name: "Тема пульта" })
    ).toBeInTheDocument();
  });

  it("перечисляет все раскладки и отмечает активную", () => {
    renderSoundRequestLauncher();

    for (const layoutId of LAYOUT_ORDER) {
      expect(
        screen.getByTestId(`choose-theme-${layoutId}`)
      ).toBeInTheDocument();
    }

    expect(screen.getByTestId("choose-theme-classic")).toHaveAttribute(
      "aria-pressed",
      "true"
    );
  });

  it("выбор темы сохраняется и попадает в ссылку на пульт", () => {
    renderSoundRequestLauncher();

    fireEvent.click(screen.getByTestId("choose-theme-fanzine"));

    expect(screen.getByTestId("choose-theme-fanzine")).toHaveAttribute(
      "aria-pressed",
      "true"
    );
    expect(
      screen.getByText(/Активная тема: Brutalist Fanzine/)
    ).toBeInTheDocument();
    expect(screen.getByTestId("link-tracklist")).toHaveAttribute(
      "href",
      "/sr/tracklist?layout=fanzine"
    );
    expect(window.localStorage.getItem("SoundRequestLayoutId")).toBe("fanzine");
  });
});
