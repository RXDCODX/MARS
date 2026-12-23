import "@testing-library/jest-dom/vitest";

import { fireEvent, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

import {
  findRootStateWrite,
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { LAYOUT_ORDER } from "../Player/layouts";
import { OVERLAY_ORDER } from "../StreamOverlay/variants";
import { SoundRequestLauncher } from "./Launcher";

let transport: RootStateTransport;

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
    transport = installRootStateTransport();
  });

  afterEach(() => {
    transport.restore();
    window.localStorage.clear();
  });

  it("показывает обе точки входа и колонку тем", () => {
    renderSoundRequestLauncher();

    expect(screen.getByTestId("link-video-screen")).toBeInTheDocument();
    expect(screen.getByTestId("link-tracklist")).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { level: 1, name: "Темы" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { level: 2, name: "Тема пульта" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { level: 2, name: "Тема оверлея" })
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

  it("перечисляет все варианты оверлея и отмечает активный", () => {
    renderSoundRequestLauncher();

    for (const variantId of OVERLAY_ORDER) {
      expect(
        screen.getByTestId(`choose-overlay-${variantId}`)
      ).toBeInTheDocument();
    }

    expect(screen.getByTestId("choose-overlay-classic")).toHaveAttribute(
      "aria-pressed",
      "true"
    );
  });

  it("выбор темы пульта сохраняется и попадает в ссылку на пульт", () => {
    renderSoundRequestLauncher();

    fireEvent.click(screen.getByTestId("choose-theme-fanzine"));

    expect(screen.getByTestId("choose-theme-fanzine")).toHaveAttribute(
      "aria-pressed",
      "true"
    );
    expect(screen.getByText(/Пульт: Brutalist Fanzine/)).toBeInTheDocument();
    expect(screen.getByTestId("link-tracklist")).toHaveAttribute(
      "href",
      "/sr/tracklist?layout=fanzine"
    );
    expect(window.localStorage.getItem("SoundRequestLayoutId")).toBe("fanzine");
  });

  it("выбор темы оверлея сохраняется и попадает в ссылку на оверлей", () => {
    renderSoundRequestLauncher();

    fireEvent.click(screen.getByTestId("choose-overlay-ticker"));

    expect(screen.getByTestId("choose-overlay-ticker")).toHaveAttribute(
      "aria-pressed",
      "true"
    );
    expect(screen.getByTestId("choose-overlay-classic")).toHaveAttribute(
      "aria-pressed",
      "false"
    );
    expect(screen.getByTestId("link-video-screen")).toHaveAttribute(
      "href",
      "/sr/player?overlay=ticker&primary"
    );
    expect(window.localStorage.getItem("SoundRequestOverlayVariant")).toBe(
      "ticker"
    );
    expect(
      findRootStateWrite(transport, "SOUND_REQUEST_OVERLAY_VARIANT")
    ).toEqual(
      expect.objectContaining({
        key: "SOUND_REQUEST_OVERLAY_VARIANT",
        value: "ticker",
      })
    );
  });
});
