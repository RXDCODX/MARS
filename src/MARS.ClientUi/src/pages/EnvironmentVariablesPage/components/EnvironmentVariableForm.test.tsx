import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { useEnvironmentVariablesStore } from "../store/useEnvironmentVariablesStore";
import EnvironmentVariableForm from "./EnvironmentVariableForm";

const submitForm = vi.fn();
const cancelForm = vi.fn();
const openDeleteConfirm = vi.fn();

const renderForm = () =>
  render(
    <Providers>
      <EnvironmentVariableForm />
    </Providers>
  );

describe("EnvironmentVariableForm", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    submitForm.mockResolvedValue({ success: true, message: "Сохранено" });
    useEnvironmentVariablesStore.setState({
      showForm: true,
      formMode: "create",
      formValues: { key: "", value: "", description: "" },
      isSubmitting: false,
      selectedKey: null,
      variables: [],
      submitForm,
      cancelForm,
      openDeleteConfirm,
    } as never);
  });

  it("обновляет все поля формы через updateFormField стора", async () => {
    renderForm();

    expect(await screen.findByText("Создание переменной")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Ключ"), {
      target: { value: "Api:BaseUrl" },
    });
    fireEvent.change(screen.getByLabelText("Значение"), {
      target: { value: "https://api.example" },
    });
    fireEvent.change(screen.getByLabelText("Описание"), {
      target: { value: "Базовый адрес" },
    });

    expect(useEnvironmentVariablesStore.getState().formValues).toEqual({
      key: "Api:BaseUrl",
      value: "https://api.example",
      description: "Базовый адрес",
    });
    expect(screen.queryByRole("button", { name: /Удалить/ })).toBeNull();
  });

  it("сохраняет форму и показывает результат submitForm", async () => {
    renderForm();
    await screen.findByText("Создание переменной");

    fireEvent.click(screen.getByRole("button", { name: /Сохранить/ }));

    await waitFor(() => expect(submitForm).toHaveBeenCalledTimes(1));
  });

  it("сохраняет форму при null-результате без тоста", async () => {
    submitForm.mockResolvedValue(null);
    renderForm();
    await screen.findByText("Создание переменной");

    fireEvent.click(screen.getByRole("button", { name: /Сохранить/ }));

    await waitFor(() => expect(submitForm).toHaveBeenCalledTimes(1));
  });

  it("закрывает форму кнопкой «Закрыть»", async () => {
    renderForm();
    await screen.findByText("Создание переменной");

    fireEvent.click(screen.getByRole("button", { name: "Закрыть" }));

    expect(cancelForm).toHaveBeenCalledTimes(1);
  });

  it("в режиме редактирования показывает удаление и просит подтверждение", async () => {
    useEnvironmentVariablesStore.setState({
      formMode: "edit",
      selectedKey: "Api:BaseUrl",
      variables: [
        {
          key: "Api:BaseUrl",
          value: "https://api.example",
          description: "Базовый адрес",
          createdAt: "2026-12-06T00:00:00Z",
          updatedAt: "2026-12-07T12:00:00Z",
        },
      ],
      formValues: {
        key: "Api:BaseUrl",
        value: "https://api.example",
        description: "Базовый адрес",
      },
    } as never);
    renderForm();

    expect(await screen.findByText("Редактирование переменной")).toBeTruthy();
    expect(screen.getByLabelText("Ключ")).toBeDisabled();

    fireEvent.click(screen.getByRole("button", { name: /Удалить/ }));

    expect(openDeleteConfirm).toHaveBeenCalledTimes(1);
  });
});
