/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import Form, {
  FormInput,
  FormItem,
  FormSelect,
  FormSwitch,
  FormTextArea,
} from "./index";

describe("Form", () => {
  it("connects the item label to the input it wraps", () => {
    renderWithProviders(
      <Form>
        <FormItem label="Имя" name="name">
          <FormInput placeholder="Введите имя" />
        </FormItem>
      </Form>
    );

    expect(screen.getByLabelText("Имя")).toBe(
      screen.getByPlaceholderText("Введите имя")
    );
  });

  it("renders a single-line input by default", () => {
    renderWithProviders(<FormInput placeholder="Поиск" />);

    expect(screen.getByPlaceholderText("Поиск").tagName).toBe("INPUT");
  });

  it("renders a textarea for as=textarea", () => {
    renderWithProviders(<FormInput as="textarea" placeholder="Описание" />);

    expect(screen.getByPlaceholderText("Описание").tagName).toBe("TEXTAREA");
  });

  it("renders the standalone textarea component", () => {
    renderWithProviders(<FormTextArea placeholder="Заметка" />);

    expect(screen.getByPlaceholderText("Заметка").tagName).toBe("TEXTAREA");
  });

  it("reports typed text through onChange", async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();

    renderWithProviders(
      <FormInput value="" onChange={onChange} placeholder="Ввод" />
    );

    await user.type(screen.getByPlaceholderText("Ввод"), "abc");

    expect(onChange).toHaveBeenCalledTimes(3);
  });

  it("shows the label of the selected option", () => {
    renderWithProviders(
      <FormSelect
        value="b"
        options={[
          { value: "a", label: "Альфа" },
          { value: "b", label: "Бета" },
        ]}
      />
    );

    expect(screen.getByText("Бета")).toBeTruthy();
  });

  it("passes the next switch value to onChange", async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();

    renderWithProviders(<FormSwitch checked={false} onChange={onChange} />);

    await user.click(screen.getByRole("switch"));

    expect(onChange).toHaveBeenCalledWith(true, expect.anything());
  });
});
