import { beforeEach, describe, expect, it, vi } from "vitest";

import type { EnvironmentVariable as EnvironmentVariableDto } from "@/shared/api/types/data-contracts";

import {
  selectFilteredVariables,
  selectLastUpdated,
  selectTotalVariables,
  useEnvironmentVariablesStore,
} from "./useEnvironmentVariablesStore";

const listMock = vi.fn();
const createMock = vi.fn();
const deleteMock = vi.fn();
const reloadMock = vi.fn();

vi.mock("@/shared/api/http-clients/EnvironmentVariable", () => ({
  EnvironmentVariable: vi.fn(function () {
    return {
      environmentVariableList: listMock,
      environmentVariableCreate: createMock,
      environmentVariableDelete: deleteMock,
      environmentVariableReloadCreate: reloadMock,
    };
  }),
}));

const makeVar = (
  overrides: Partial<EnvironmentVariableDto> = {}
): EnvironmentVariableDto => ({
  key: "KEY",
  value: "val",
  description: "desc",
  createdAt: "2020-01-01T00:00:00Z",
  updatedAt: "2020-01-01T00:00:00Z",
  ...overrides,
});

describe("useEnvironmentVariablesStore", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useEnvironmentVariablesStore.setState({
      variables: [],
      filteredVariables: [],
      searchQuery: "",
      sortDirection: "asc",
      selectedKey: null,
      showForm: false,
      formMode: "create",
      formValues: { key: "", value: "", description: "" },
      isLoading: false,
      isSubmitting: false,
      isReloading: false,
      isDeleting: false,
      error: "",
      confirmDeleteKey: null,
    });
  });

  it("загружает переменные", async () => {
    listMock.mockResolvedValue({
      data: { success: true, data: [makeVar()] },
    });

    const result = await useEnvironmentVariablesStore
      .getState()
      .loadVariables();

    expect(result).toBeNull();
    expect(useEnvironmentVariablesStore.getState().variables).toHaveLength(1);
    expect(useEnvironmentVariablesStore.getState().isLoading).toBe(false);
    expect(useEnvironmentVariablesStore.getState().error).toBe("");
  });

  it("сохраняет ошибку загрузки", async () => {
    listMock.mockResolvedValue({
      data: { success: false, message: "ошибка" },
    });

    const result = await useEnvironmentVariablesStore
      .getState()
      .loadVariables();

    expect(result?.success).toBe(false);
    expect(useEnvironmentVariablesStore.getState().variables).toEqual([]);
    expect(useEnvironmentVariablesStore.getState().error).toBe("ошибка");
    expect(useEnvironmentVariablesStore.getState().isLoading).toBe(false);
  });

  it("сохраняет ошибку при исключении", async () => {
    listMock.mockRejectedValue(new Error("сеть"));

    const result = await useEnvironmentVariablesStore
      .getState()
      .loadVariables();

    expect(result?.success).toBe(false);
    expect(useEnvironmentVariablesStore.getState().error).toContain("сеть");
    expect(useEnvironmentVariablesStore.getState().isLoading).toBe(false);
  });

  it("фильтрует и сортирует", () => {
    useEnvironmentVariablesStore.setState({
      variables: [
        {
          key: "B",
          value: "2",
          description: "d2",
          updatedAt: "2020-01-01T00:00:00Z",
        } as any,
        {
          key: "A",
          value: "1",
          description: "d1",
          updatedAt: "2020-01-01T00:00:00Z",
        } as any,
      ],
      searchQuery: "",
      sortDirection: "asc",
    });

    useEnvironmentVariablesStore.getState().setSearchQuery("a");

    const state = useEnvironmentVariablesStore.getState();
    expect(state.filteredVariables).toHaveLength(1);
    expect(state.filteredVariables[0].key).toBe("A");
  });

  it("очищает поиск", () => {
    useEnvironmentVariablesStore.setState({ searchQuery: "x" });
    useEnvironmentVariablesStore.getState().clearSearch();
    expect(useEnvironmentVariablesStore.getState().searchQuery).toBe("");
  });

  it("переключает направление сортировки", () => {
    useEnvironmentVariablesStore.getState().toggleSortDirection();
    expect(useEnvironmentVariablesStore.getState().sortDirection).toBe("desc");
  });

  it("обновляет поле формы", () => {
    useEnvironmentVariablesStore.getState().updateFormField("key", "K");
    expect(useEnvironmentVariablesStore.getState().formValues.key).toBe("K");
  });

  it("отменяет форму", () => {
    useEnvironmentVariablesStore.setState({ showForm: true, selectedKey: "K" });
    useEnvironmentVariablesStore.getState().cancelForm();
    const state = useEnvironmentVariablesStore.getState();
    expect(state.showForm).toBe(false);
    expect(state.selectedKey).toBeNull();
    expect(state.formMode).toBe("create");
  });

  it("выбирает переменную", () => {
    useEnvironmentVariablesStore.setState({
      variables: [
        {
          key: "K",
          value: "V",
          description: "D",
          updatedAt: "2020-01-01T00:00:00Z",
        } as any,
      ],
    });
    useEnvironmentVariablesStore.getState().selectVariable("K");
    const state = useEnvironmentVariablesStore.getState();
    expect(state.selectedKey).toBe("K");
    expect(state.showForm).toBe(true);
    expect(state.formMode).toBe("edit");
    expect(state.formValues.key).toBe("K");
  });

  it("начинает создание", () => {
    useEnvironmentVariablesStore.getState().startCreate();
    const state = useEnvironmentVariablesStore.getState();
    expect(state.showForm).toBe(true);
    expect(state.formMode).toBe("create");
    expect(state.selectedKey).toBeNull();
  });

  it("открывает и закрывает подтверждение удаления", () => {
    useEnvironmentVariablesStore.setState({ selectedKey: "K" });
    useEnvironmentVariablesStore.getState().openDeleteConfirm();
    expect(useEnvironmentVariablesStore.getState().confirmDeleteKey).toBe("K");
    useEnvironmentVariablesStore.getState().closeDeleteConfirm();
    expect(useEnvironmentVariablesStore.getState().confirmDeleteKey).toBeNull();
  });

  it("submitForm возвращает ошибку при пустом ключе", async () => {
    const result = await useEnvironmentVariablesStore.getState().submitForm();
    expect(result?.success).toBe(false);
  });

  it("submitForm создаёт переменную", async () => {
    useEnvironmentVariablesStore.setState({
      formValues: { key: "K", value: "V", description: "D" },
      formMode: "create",
    });
    createMock.mockResolvedValue({ data: { success: true } });
    listMock.mockResolvedValue({ data: { success: true, data: [] } });

    const result = await useEnvironmentVariablesStore.getState().submitForm();

    expect(createMock).toHaveBeenCalled();
    expect(result?.success).toBe(true);
    expect(useEnvironmentVariablesStore.getState().isSubmitting).toBe(false);
  });

  it("deleteVariable удаляет", async () => {
    useEnvironmentVariablesStore.setState({ confirmDeleteKey: "K" });
    deleteMock.mockResolvedValue({ data: { success: true } });
    listMock.mockResolvedValue({ data: { success: true, data: [] } });

    const result = await useEnvironmentVariablesStore
      .getState()
      .deleteVariable();

    expect(deleteMock).toHaveBeenCalledWith("K");
    expect(result?.success).toBe(true);
    expect(useEnvironmentVariablesStore.getState().confirmDeleteKey).toBeNull();
    expect(useEnvironmentVariablesStore.getState().isDeleting).toBe(false);
  });

  it("reloadVariables перезагружает", async () => {
    reloadMock.mockResolvedValue({ data: { success: true } });
    listMock.mockResolvedValue({ data: { success: true, data: [] } });

    const result = await useEnvironmentVariablesStore
      .getState()
      .reloadVariables();

    expect(result?.success).toBe(true);
    expect(useEnvironmentVariablesStore.getState().isReloading).toBe(false);
  });

  it("reloadVariables возвращает операцию при неуспехе и ошибку при исключении", async () => {
    reloadMock.mockResolvedValueOnce({
      data: { success: false, message: "no" },
    });
    await expect(
      useEnvironmentVariablesStore.getState().reloadVariables()
    ).resolves.toMatchObject({ success: false });
    reloadMock.mockRejectedValueOnce(new Error("boom"));
    await expect(
      useEnvironmentVariablesStore.getState().reloadVariables()
    ).resolves.toMatchObject({ success: false });
    expect(useEnvironmentVariablesStore.getState().isReloading).toBe(false);
  });

  it("submitForm при исключении и при неуспехе create", async () => {
    useEnvironmentVariablesStore.setState({
      formValues: { key: "K", value: "V", description: "" },
      formMode: "create",
    });
    createMock.mockRejectedValueOnce(new Error("net"));
    await expect(
      useEnvironmentVariablesStore.getState().submitForm()
    ).resolves.toMatchObject({ success: false });
    createMock.mockResolvedValueOnce({
      data: { success: false, message: "bad" },
    });
    await expect(
      useEnvironmentVariablesStore.getState().submitForm()
    ).resolves.toMatchObject({ success: false });
    expect(useEnvironmentVariablesStore.getState().isSubmitting).toBe(false);
  });

  it("deleteVariable без ключа и при исключении", async () => {
    await expect(
      useEnvironmentVariablesStore.getState().deleteVariable()
    ).resolves.toMatchObject({ success: false });
    useEnvironmentVariablesStore.setState({ confirmDeleteKey: "K" });
    deleteMock.mockRejectedValueOnce(new Error("del"));
    await expect(
      useEnvironmentVariablesStore.getState().deleteVariable()
    ).resolves.toMatchObject({ success: false });
    expect(useEnvironmentVariablesStore.getState().confirmDeleteKey).toBeNull();
  });

  it("loadVariables с focusKey выбирает загруженную переменную в форму", async () => {
    listMock.mockResolvedValue({
      data: { success: true, data: [makeVar({ key: "K2" })] },
    });
    useEnvironmentVariablesStore.setState({
      showForm: true,
      formMode: "create",
    });
    await useEnvironmentVariablesStore
      .getState()
      .loadVariables({ showToast: true, focusKey: "K2" });
    const state = useEnvironmentVariablesStore.getState();
    expect(state.selectedKey).toBe("K2");
    expect(state.formMode).toBe("edit");
    expect(state.formValues.key).toBe("K2");
  });

  it("селекторы отдают отфильтрованный список,total и дату обновления", () => {
    const variables = [
      {
        key: "A",
        value: "1",
        description: "",
        updatedAt: "2021-01-01T00:00:00Z",
      },
      {
        key: "B",
        value: "2",
        description: "",
        updatedAt: "2022-01-01T00:00:00Z",
      },
    ] as never[];
    useEnvironmentVariablesStore.setState({
      variables: variables as never,
      filteredVariables: variables as never,
    });
    const state = useEnvironmentVariablesStore.getState();
    expect(selectFilteredVariables(state)).toHaveLength(2);
    expect(selectTotalVariables(state)).toBe(2);
    expect(selectLastUpdated(state)).toBe("2022-01-01T00:00:00Z");
  });

  it("selectVariable с отсутствующим ключом не меняет состояние", () => {
    useEnvironmentVariablesStore.getState().selectVariable("missing");
    expect(useEnvironmentVariablesStore.getState().selectedKey).toBeNull();
  });
});
