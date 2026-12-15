import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

vi.mock("./AFKScreen", () => ({
  default: () => <div data-testid="afk-screen" />,
}));

import AFKScreenDemo from "./AFKScreenDemo";

describe("AFKScreenDemo", () => {
  it("меняет конфиг и запускает/останавливает демо", () => {
    render(<AFKScreenDemo />);
    const videoInput = screen.getByDisplayValue("6oMsWcCDGnw");
    fireEvent.change(videoInput, { target: { value: "abc" } });
    expect((videoInput as HTMLInputElement).value).toBe("abc");

    fireEvent.click(screen.getByText("Start Demo"));
    expect(screen.getByTestId("afk-screen")).toBeTruthy();
    expect(screen.getByText("Stop Demo")).toBeTruthy();

    fireEvent.click(screen.getByText("Stop Demo"));
    expect(screen.queryByTestId("afk-screen")).toBeNull();
  });
});
