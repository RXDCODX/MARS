import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { useEnvironmentVariablesStore } from "../store/useEnvironmentVariablesStore";
import EnvironmentVariableDeleteModal from "./EnvironmentVariableDeleteModal";

describe("EnvironmentVariableDeleteModal", () => {
  beforeEach(() => {
    useEnvironmentVariablesStore.setState({
      confirmDeleteKey: "MY_KEY",
      isDeleting: false,
      deleteVariable: vi.fn().mockResolvedValue({
        success: true,
        message: "Удалено",
      }) as never,
      closeDeleteConfirm: vi.fn() as never,
    });
  });

  it("показывает ключ и удаляет по кнопке", async () => {
    renderWithProviders(<EnvironmentVariableDeleteModal />);
    expect(screen.getByText("MY_KEY")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Удалить" }));
    await waitFor(() =>
      expect(
        useEnvironmentVariablesStore.getState().deleteVariable
      ).toHaveBeenCalled()
    );
  });

  it("отмена зовёт closeDeleteConfirm", () => {
    renderWithProviders(<EnvironmentVariableDeleteModal />);
    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));
    expect(
      useEnvironmentVariablesStore.getState().closeDeleteConfirm
    ).toHaveBeenCalled();
  });
});
