import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { useTwitchUsersStore } from "../store/useTwitchUsersStore";
import TwitchUserDeleteModal from "./TwitchUserDeleteModal";

describe("TwitchUserDeleteModal", () => {
  beforeEach(() => {
    useTwitchUsersStore.setState({
      confirmDeleteId: "42",
      confirmDeleteName: "Pyro",
      isDeleting: false,
      deleteUser: vi
        .fn()
        .mockResolvedValue({ success: true, message: "Удалён" }) as never,
      closeDeleteConfirm: vi.fn() as never,
    });
  });

  it("показывает имя и удаляет по кнопке", async () => {
    renderWithProviders(<TwitchUserDeleteModal />);
    expect(screen.getByText("Pyro")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Удалить" }));
    await waitFor(() =>
      expect(useTwitchUsersStore.getState().deleteUser).toHaveBeenCalled()
    );
  });

  it("отмена зовёт closeDeleteConfirm", () => {
    renderWithProviders(<TwitchUserDeleteModal />);
    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));
    expect(
      useTwitchUsersStore.getState().closeDeleteConfirm
    ).toHaveBeenCalled();
  });
});
