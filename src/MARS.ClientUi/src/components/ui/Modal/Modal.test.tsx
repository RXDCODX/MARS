/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import Modal from "./index";

describe("Modal", () => {
  it("renders nothing while show is false", () => {
    renderWithProviders(
      <Modal show={false} title="Заголовок">
        Содержимое
      </Modal>
    );

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.queryByText("Содержимое")).toBeNull();
  });

  it("renders title and body and drops the footer when open", () => {
    renderWithProviders(
      <Modal show title="Заголовок">
        Содержимое
      </Modal>
    );

    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(screen.getByText("Заголовок")).toBeTruthy();
    expect(screen.getByText("Содержимое")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /ok/i })).toBeNull();
  });

  it("maps the size name to the dialog width", () => {
    const { rerender } = renderWithProviders(
      <Modal show size="sm">
        Малое
      </Modal>
    );

    expect(screen.getByRole("dialog").style.width).toBe("400px");

    rerender(
      <Modal show size="xl">
        Большое
      </Modal>
    );

    expect(screen.getByRole("dialog").style.width).toBe("1000px");
  });

  it("prefers an explicit width over the size name", () => {
    renderWithProviders(
      <Modal show size="sm" width={1200}>
        Широкое
      </Modal>
    );

    expect(screen.getByRole("dialog").style.width).toBe("1200px");
  });

  it("calls onHide when the close button is pressed", async () => {
    const onHide = vi.fn();
    const user = userEvent.setup();

    renderWithProviders(
      <Modal show onHide={onHide}>
        Содержимое
      </Modal>
    );

    await user.click(screen.getByRole("button", { name: "Close" }));

    expect(onHide).toHaveBeenCalledTimes(1);
  });
});
