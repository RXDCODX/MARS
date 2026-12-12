/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import Alert from "./index";

/**
 * Вариант — не оформление, а отображение в тип antd: именно от него зависят
 * иконка и цвет. Поэтому проверяется класс, который antd ставит по типу, а не
 * только факт отрисовки.
 */
const variantClasses = [
  ["primary", "ant-alert-info"],
  ["secondary", "ant-alert-info"],
  ["success", "ant-alert-success"],
  ["danger", "ant-alert-error"],
  ["warning", "ant-alert-warning"],
  ["info", "ant-alert-info"],
] as const;

describe("Alert", () => {
  it("renders the title and the description", () => {
    renderWithProviders(
      <Alert title="Внимание" description="Данные устарели" />
    );

    expect(screen.getByText("Внимание")).toBeTruthy();
    expect(screen.getByText("Данные устарели")).toBeTruthy();
    expect(screen.getByRole("alert")).toBeTruthy();
  });

  it.each(variantClasses)(
    "maps the %s variant to the %s antd type",
    (variant, className) => {
      renderWithProviders(<Alert variant={variant} title="Сообщение" />);

      expect(screen.getByRole("alert").className).toContain(className);
    }
  );

  it("renders a close button only when dismissible", () => {
    const { rerender } = renderWithProviders(<Alert title="Сообщение" />);

    expect(screen.queryByRole("button")).toBeNull();

    rerender(<Alert title="Сообщение" dismissible />);

    expect(screen.getByRole("button")).toBeTruthy();
  });

  it("calls onClose when the close button is pressed", async () => {
    const onClose = vi.fn();
    const user = userEvent.setup();

    renderWithProviders(
      <Alert title="Сообщение" dismissible onClose={onClose} />
    );

    await user.click(screen.getByRole("button"));

    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it("removes itself after being dismissed", async () => {
    const user = userEvent.setup();

    renderWithProviders(<Alert title="Сообщение" dismissible />);

    await user.click(screen.getByRole("button"));

    expect(screen.queryByRole("alert")).toBeNull();
  });
});
