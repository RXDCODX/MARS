import { beforeEach, describe, expect, it } from "vitest";

import { useWaifuRollStore } from "./useWaifuRollStore";

describe("useWaifuRollStore", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      mode: "waifu",
      waifus: [],
      husbands: [],
      twitchUsers: {},
      audios: [],
      searchQuery: "",
      sortDirection: "desc",
      isLoading: false,
      isSubmitting: false,
      isDeleting: false,
      isTwitchUsersLoading: false,
      twitchUsersLoaded: false,
      error: "",
      showForm: false,
      formMode: "create",
      waifuFormValues: {} as any,
      husbandFormValues: {} as any,
      editingTwitchId: undefined,
      confirmDeleteId: undefined,
      confirmUnmergeId: undefined,
    });
  });

  it("переключает режим", () => {
    useWaifuRollStore.getState().setMode("husband");
    expect(useWaifuRollStore.getState().mode).toBe("husband");
    expect(useWaifuRollStore.getState().showForm).toBe(false);
  });

  it("управляет поиском и сортировкой", () => {
    useWaifuRollStore.getState().setSearchQuery("q");
    useWaifuRollStore.getState().toggleSortDirection();
    expect(useWaifuRollStore.getState().searchQuery).toBe("q");
    expect(useWaifuRollStore.getState().sortDirection).toBe("asc");
  });

  it("открывает форму создания", () => {
    useWaifuRollStore.getState().startCreate();
    expect(useWaifuRollStore.getState().showForm).toBe(true);
    expect(useWaifuRollStore.getState().formMode).toBe("create");
  });

  it("управляет подтверждениями", () => {
    useWaifuRollStore.getState().confirmDelete("id");
    expect(useWaifuRollStore.getState().confirmDeleteId).toBe("id");
    useWaifuRollStore.getState().cancelDelete();
    expect(useWaifuRollStore.getState().confirmDeleteId).toBeUndefined();

    useWaifuRollStore.getState().confirmUnmerge("id");
    expect(useWaifuRollStore.getState().confirmUnmergeId).toBe("id");
    useWaifuRollStore.getState().cancelUnmerge();
    expect(useWaifuRollStore.getState().confirmUnmergeId).toBeUndefined();
  });

  it("отменяет форму", () => {
    useWaifuRollStore.getState().startCreate();
    useWaifuRollStore.getState().cancelForm();
    expect(useWaifuRollStore.getState().showForm).toBe(false);
  });

  it("переключается на мужа и редактирование", () => {
    useWaifuRollStore.setState({ husbands: [{ twitchId: "t1" } as any] });
    useWaifuRollStore.getState().switchToHusbandAndEdit("t1");
    expect(useWaifuRollStore.getState().mode).toBe("husband");
    expect(useWaifuRollStore.getState().editingTwitchId).toBe("t1");
  });
});
