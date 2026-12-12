import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => {},
}));

import AutoMessageBillboard from "./AutoMessageBillboard";

/**
 * Билборд принимает готовые сообщения пропсом — это путь сторибука и
 * демо-страницы. Плашка анимированная, но текст читается как обычный.
 */
describe("AutoMessageBillboard", () => {
  it("показывает первое сообщение из очереди", async () => {
    render(<AutoMessageBillboard messages={["Первое сообщение"]} />);

    expect(await screen.findByText("Первое сообщение")).toBeTruthy();
    expect(screen.getByTestId("obs-auto-message")).toBeTruthy();
  });

  it("не показывает плашку без сообщений", () => {
    render(<AutoMessageBillboard messages={[]} />);

    const billboard = screen.getByTestId("obs-auto-message");

    expect(billboard).toBeEmptyDOMElement();
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    expect(screen.queryByText("Первое сообщение")).not.toBeInTheDocument();
  });
});
