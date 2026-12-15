import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { useEnvironmentVariablesStore } from "../store/useEnvironmentVariablesStore";
import EnvironmentVariablesToolbar from "./EnvironmentVariablesToolbar";

describe("EnvironmentVariablesToolbar", () => {
  beforeEach(() => {
    useEnvironmentVariablesStore.setState({
      searchQuery: "abc",
      sortDirection: "asc",
      isLoading: false,
      isReloading: false,
      selectedKey: "KEY1",
      setSearchQuery: vi.fn() as never,
      clearSearch: vi.fn() as never,
      toggleSortDirection: vi.fn() as never,
      loadVariables: vi
        .fn()
        .mockResolvedValue({ success: true, message: "ok" }) as never,
      reloadVariables: vi
        .fn()
        .mockResolvedValue({ success: true, message: "reloaded" }) as never,
      startCreate: vi.fn() as never,
    });
  });

  it("поиск, очистка и сортировка зовут стор", () => {
    renderWithProviders(<EnvironmentVariablesToolbar />);
    const input = screen.getByLabelText("Поиск переменных");
    fireEvent.change(input, { target: { value: "xyz" } });
    expect(
      useEnvironmentVariablesStore.getState().setSearchQuery
    ).toHaveBeenCalledWith("xyz");

    fireEvent.click(screen.getByRole("button", { name: "Очистить" }));
    expect(
      useEnvironmentVariablesStore.getState().clearSearch
    ).toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: /Сортировка/ }));
    expect(
      useEnvironmentVariablesStore.getState().toggleSortDirection
    ).toHaveBeenCalled();
  });

  it("Обновить список зовёт loadVariables с focusKey и тостит результат", async () => {
    renderWithProviders(<EnvironmentVariablesToolbar />);
    fireEvent.click(screen.getByRole("button", { name: /Обновить список/ }));

    await waitFor(() => {
      expect(
        useEnvironmentVariablesStore.getState().loadVariables
      ).toHaveBeenCalledWith({
        showToast: true,
        focusKey: "KEY1",
      });
    });
    expect(await screen.findByText("ok")).toBeTruthy();
  });

  it("Перезагрузить зовёт reloadVariables, Новая переменная — startCreate", async () => {
    renderWithProviders(<EnvironmentVariablesToolbar />);

    fireEvent.click(
      screen.getByRole("button", { name: /Перезагрузить с сервера/ })
    );
    await waitFor(() =>
      expect(
        useEnvironmentVariablesStore.getState().reloadVariables
      ).toHaveBeenCalled()
    );
    expect(await screen.findByText("reloaded")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Новая переменная/ }));
    expect(
      useEnvironmentVariablesStore.getState().startCreate
    ).toHaveBeenCalled();
  });
});
