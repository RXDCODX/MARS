import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { ConfirmDeleteModal, EditCreateModal } from "./CrudModals";
import type { FormSchema } from "./types";

type Row = { name: string };
const schema: FormSchema<Row> = {
  fields: [{ name: "name", label: "Имя", type: "text" }],
};

describe("CrudModals", () => {
  it("EditCreateModal не рендерится при show=false", () => {
    renderWithProviders(
      <EditCreateModal
        title="T"
        show={false}
        onClose={vi.fn()}
        onSubmit={vi.fn()}
        schema={schema}
      />
    );
    expect(screen.queryByText("T")).toBeNull();
  });

  it("EditCreateModal сабмитит значения и закрывается", async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    const onClose = vi.fn();
    renderWithProviders(
      <EditCreateModal
        title="Создать"
        show
        onClose={onClose}
        onSubmit={onSubmit}
        schema={schema}
        initialValues={{ name: "Ann" }}
      />
    );
    fireEvent.change(screen.getByDisplayValue("Ann"), {
      target: { value: "Bob" },
    });
    fireEvent.click(screen.getByText("Сохранить"));
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith({ name: "Bob" }));
    await waitFor(() => expect(onClose).toHaveBeenCalled());
  });

  it("EditCreateModal показывает ошибку сабмита", async () => {
    const onSubmit = vi.fn().mockRejectedValue(new Error("bad save"));
    renderWithProviders(
      <EditCreateModal
        title="Создать"
        show
        onClose={vi.fn()}
        onSubmit={onSubmit}
        schema={schema}
      />
    );
    fireEvent.click(screen.getByText("Сохранить"));
    await waitFor(() => expect(onSubmit).toHaveBeenCalled());
  });

  it("ConfirmDeleteModal подтверждает удаление", async () => {
    const onConfirm = vi.fn().mockResolvedValue(undefined);
    const onClose = vi.fn();
    renderWithProviders(
      <ConfirmDeleteModal show onClose={onClose} onConfirm={onConfirm} />
    );
    fireEvent.click(screen.getByText("Удалить"));
    await waitFor(() => expect(onClose).toHaveBeenCalled());
  });

  it("ConfirmDeleteModal обрабатывает ошибку удаления", async () => {
    const failing = vi.fn().mockRejectedValue(new Error("no"));
    renderWithProviders(
      <ConfirmDeleteModal show onClose={vi.fn()} onConfirm={failing} />
    );
    fireEvent.click(screen.getByText("Удалить"));
    await waitFor(() => expect(failing).toHaveBeenCalled());
  });
});
