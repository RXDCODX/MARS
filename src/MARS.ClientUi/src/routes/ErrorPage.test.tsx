import { fireEvent, render, screen } from "@testing-library/react";
import { AlertTriangle } from "lucide-react";
import { describe, expect, it } from "vitest";

import { ErrorPage } from "./ErrorPage";

describe("ErrorPage", () => {
  it("404 показывает «Страница не найдена»", () => {
    render(<ErrorPage typeError="404" />);
    expect(screen.getByText("Страница не найдена")).toBeTruthy();
  });

  it("500 показывает «Внутренняя ошибка сервера»", () => {
    render(<ErrorPage typeError="500" />);
    expect(screen.getByText("Внутренняя ошибка сервера")).toBeTruthy();
  });

  it("неизвестный тип — fallback, иконка рендерится", () => {
    const { container } = render(
      <ErrorPage typeError="418" icon={AlertTriangle} />
    );
    expect(screen.getByText("Неизвестная ошибка")).toBeTruthy();
    expect(container.querySelector("svg")).toBeTruthy();
  });

  it("кнопка перезагрузки не падает", () => {
    render(<ErrorPage typeError="404" />);
    fireEvent.click(
      screen.getByRole("button", { name: "Перезагрузить страницу" })
    );
    expect(screen.getByText("Страница не найдена")).toBeTruthy();
  });
});
