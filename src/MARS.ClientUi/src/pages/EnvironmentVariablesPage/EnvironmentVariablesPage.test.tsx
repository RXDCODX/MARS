import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import EnvironmentVariablesPage from "./EnvironmentVariablesPage";

const store = vi.hoisted(
  () =>
    ({
      variables: [] as unknown[],
      filteredVariables: [] as unknown[],
      searchQuery: "",
      sortDirection: "asc" as const,
      selectedKey: null,
      showForm: false,
      formMode: "create" as const,
      formValues: { key: "", value: "", description: "" },
      isLoading: false,
      isSubmitting: false,
      isReloading: false,
      isDeleting: false,
      error: "",
      confirmDeleteKey: null,
      loadVariables: vi.fn().mockResolvedValue(null),
      reloadVariables: vi.fn(),
      selectVariable: vi.fn(),
      startCreate: vi.fn(),
      setSearchQuery: vi.fn(),
      clearSearch: vi.fn(),
      toggleSortDirection: vi.fn(),
      updateFormField: vi.fn(),
      cancelForm: vi.fn(),
      submitForm: vi.fn(),
      openDeleteConfirm: vi.fn(),
      closeDeleteConfirm: vi.fn(),
      deleteVariable: vi.fn(),
    }) as Record<string, unknown>
);

vi.mock("./store/useEnvironmentVariablesStore", () => ({
  useEnvironmentVariablesStore: (selector: (state: unknown) => unknown) =>
    selector(store),
  selectFilteredVariables: (state: Record<string, unknown>) =>
    state.filteredVariables,
  selectTotalVariables: (state: Record<string, unknown>) =>
    (state.variables as unknown[]).length,
  selectLastUpdated: (state: Record<string, unknown>) =>
    (state.variables as Array<{ updatedAt: string }>)[0]?.updatedAt ?? "",
}));

const renderPage = () =>
  render(
    <Providers>
      <EnvironmentVariablesPage />
    </Providers>
  );

describe("EnvironmentVariablesPage", () => {
  beforeEach(() => {
    store.variables = [];
    store.filteredVariables = [];
    store.error = "";
    store.isLoading = false;
    store.loadVariables = vi.fn().mockResolvedValue(null);
  });

  it("renders the page shell with an empty state and no network call to a real client", () => {
    renderPage();

    expect(screen.getByText(/Управление переменными окружения/)).toBeTruthy();
    expect(
      screen.getByText(/Создайте первую переменную окружения/)
    ).toBeTruthy();
    expect(store.loadVariables).toHaveBeenCalled();
  });

  it("renders variables loaded into the store", () => {
    const variable = {
      key: "Api:BaseUrl",
      value: "https://api.example",
      description: "Базовый адрес API",
      createdAt: "2026-12-06T00:00:00Z",
      updatedAt: "2026-12-06T00:00:00Z",
    };
    store.variables = [variable];
    store.filteredVariables = [variable];

    renderPage();

    expect(screen.getByText("Api:BaseUrl")).toBeTruthy();
    expect(screen.getByText("Базовый адрес API")).toBeTruthy();
    expect(screen.getByText("https://api.example")).toBeTruthy();
    expect(screen.getByText("1 переменных")).toBeTruthy();
  });

  it("shows the store error in an alert", () => {
    store.error = "Сервер недоступен";

    renderPage();

    expect(screen.getByText("Сервер недоступен")).toBeTruthy();
  });
});
