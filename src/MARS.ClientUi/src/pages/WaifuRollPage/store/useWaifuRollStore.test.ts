import { beforeEach, describe, expect, it, vi } from "vitest";

import type { TwitchUserDto } from "@/shared/api/types/data-contracts";

// Справочник Twitch-профилей: один запрос на страницу, поэтому двойной вызов
// (StrictMode, повторный рендер) не должен порождать второй HTTP-запрос.
const { twitchUsersListMock, waifuApiMocks } = vi.hoisted(() => ({
  twitchUsersListMock: vi.fn(),
  waifuApiMocks: {
    waifusList: vi.fn(),
    waifusCreate: vi.fn(),
    waifusUpdate: vi.fn(),
    waifusDelete: vi.fn(),
    husbandsList: vi.fn(),
    husbandsUpdate: vi.fn(),
    husbandsDelete: vi.fn(),
    husbandsUnmerge: vi.fn(),
    audiosList: vi.fn(),
    audiosCreate: vi.fn(),
    audiosDelete: vi.fn(),
  },
}));

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: class {
    twitchUsersList = twitchUsersListMock;
  },
}));

vi.mock("@/shared/api/http-clients/WaifuRoll", () => ({
  WaifuRoll: class {
    waifuRollWaifusList = waifuApiMocks.waifusList;
    waifuRollWaifusCreate = waifuApiMocks.waifusCreate;
    waifuRollWaifusUpdate = waifuApiMocks.waifusUpdate;
    waifuRollWaifusDelete = waifuApiMocks.waifusDelete;
    waifuRollHusbandsList = waifuApiMocks.husbandsList;
    waifuRollHusbandsUpdate = waifuApiMocks.husbandsUpdate;
    waifuRollHusbandsDelete = waifuApiMocks.husbandsDelete;
    waifuRollHusbandsUnmergeCreate = waifuApiMocks.husbandsUnmerge;
    waifuRollAudiosList = waifuApiMocks.audiosList;
    waifuRollAudiosCreate = waifuApiMocks.audiosCreate;
    waifuRollAudiosDelete = waifuApiMocks.audiosDelete;
  },
}));

import { useWaifuRollStore } from "./useWaifuRollStore";

const user = (overrides: Partial<TwitchUserDto> = {}): TwitchUserDto => ({
  twitchId: "42",
  userLogin: "pyro",
  displayName: "Pyro",
  isModerator: false,
  isVip: false,
  isBroadcaster: false,
  isSimpleUser: false,
  isInBlockList: false,
  lastUpdated: "2000-01-01T00:00:00Z",
  createdAt: "2000-01-01T00:00:00Z",
  ...overrides,
});

const okResponse = (users: TwitchUserDto[]) => ({
  data: { success: true, data: users },
});

describe("useWaifuRollStore — loadTwitchUsers", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    useWaifuRollStore.setState({
      twitchUsers: {},
      twitchUsersLoaded: false,
      isTwitchUsersLoading: false,
      error: "",
    });
  });

  it("делает один HTTP-запрос на два одновременных вызова", async () => {
    const pending = Promise.withResolvers<unknown>();
    twitchUsersListMock.mockReturnValueOnce(pending.promise);

    const first = useWaifuRollStore.getState().loadTwitchUsers();
    const second = useWaifuRollStore.getState().loadTwitchUsers();

    expect(twitchUsersListMock).toHaveBeenCalledTimes(1);

    pending.resolve(okResponse([user()]));
    await Promise.all([first, second]);

    expect(useWaifuRollStore.getState().twitchUsers["42"]).toEqual(user());
  });

  it("кэширует справочник по twitchId и не запрашивает его повторно", async () => {
    twitchUsersListMock.mockResolvedValue(okResponse([user()]));

    await useWaifuRollStore.getState().loadTwitchUsers();
    await useWaifuRollStore.getState().loadTwitchUsers();

    expect(twitchUsersListMock).toHaveBeenCalledTimes(1);
    expect(useWaifuRollStore.getState().twitchUsers["42"]).toEqual(user());
    expect(useWaifuRollStore.getState().twitchUsersLoaded).toBe(true);
  });

  it("не падает при ошибке сети и оставляет аватары-заглушки", async () => {
    twitchUsersListMock.mockRejectedValue(new Error("сеть недоступна"));

    await expect(
      useWaifuRollStore.getState().loadTwitchUsers()
    ).resolves.toBeUndefined();

    const state = useWaifuRollStore.getState();
    expect(state.isTwitchUsersLoading).toBe(false);
    expect(state.twitchUsers).toEqual({});
    expect(state.twitchUsersLoaded).toBe(false);
  });
});

describe("useWaifuRollStore — локальные действия", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      mode: "waifu",
      searchQuery: "",
      sortDirection: "desc",
      showForm: false,
      formMode: "create",
      editingTwitchId: undefined,
      confirmDeleteId: undefined,
      confirmUnmergeId: undefined,
      husbands: [],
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

  it("открывает и отменяет форму создания", () => {
    useWaifuRollStore.getState().startCreate();
    expect(useWaifuRollStore.getState().showForm).toBe(true);
    useWaifuRollStore.getState().cancelForm();
    expect(useWaifuRollStore.getState().showForm).toBe(false);
  });

  it("управляет подтверждениями удаления и расстыковки", () => {
    useWaifuRollStore.getState().confirmDelete("id");
    expect(useWaifuRollStore.getState().confirmDeleteId).toBe("id");
    useWaifuRollStore.getState().cancelDelete();
    expect(useWaifuRollStore.getState().confirmDeleteId).toBeUndefined();
    useWaifuRollStore.getState().confirmUnmerge("id");
    expect(useWaifuRollStore.getState().confirmUnmergeId).toBe("id");
    useWaifuRollStore.getState().cancelUnmerge();
    expect(useWaifuRollStore.getState().confirmUnmergeId).toBeUndefined();
  });

  it("переключается на мужа и редактирование", () => {
    useWaifuRollStore.setState({ husbands: [{ twitchId: "t1" } as never] });
    useWaifuRollStore.getState().switchToHusbandAndEdit("t1");
    expect(useWaifuRollStore.getState().mode).toBe("husband");
    expect(useWaifuRollStore.getState().editingTwitchId).toBe("t1");
  });
});

describe("useWaifuRollStore — загрузка и мутации", () => {
  const ok = (data: unknown) => ({
    data: { success: true, data, message: "ok" },
  });
  const fail = (message: string) => ({ data: { success: false, message } });

  beforeEach(() => {
    vi.resetAllMocks();
    useWaifuRollStore.setState({
      waifus: [],
      husbands: [],
      audios: [],
      isLoading: false,
      isSubmitting: false,
      isDeleting: false,
      error: "",
      showForm: true,
      formMode: "create",
    });
  });

  it("loadWaifus/loadHusbands/loadAudios при успехе и ошибке", async () => {
    waifuApiMocks.waifusList.mockResolvedValue(ok([{ shikiId: 1 }]));
    await useWaifuRollStore.getState().loadWaifus();
    expect(useWaifuRollStore.getState().waifus).toHaveLength(1);

    waifuApiMocks.husbandsList.mockResolvedValue(fail("husbands down"));
    await expect(
      useWaifuRollStore.getState().loadHusbands()
    ).resolves.toMatchObject({ success: false });
    expect(useWaifuRollStore.getState().error).toBe("husbands down");

    waifuApiMocks.audiosList.mockRejectedValue(new Error("net"));
    await useWaifuRollStore.getState().loadAudios({ showToast: false });
    waifuApiMocks.audiosList.mockResolvedValue(ok([{ id: "a" }]));
    await useWaifuRollStore.getState().loadAudios();
    expect(useWaifuRollStore.getState().audios).toHaveLength(1);
  });

  it("submitWaifu в create и edit, submitHusband без id и с id", async () => {
    waifuApiMocks.waifusCreate.mockResolvedValue(ok({}));
    waifuApiMocks.waifusList.mockResolvedValue(ok([]));
    await expect(
      useWaifuRollStore.getState().submitWaifu()
    ).resolves.toMatchObject({ success: true });
    expect(useWaifuRollStore.getState().showForm).toBe(false);

    useWaifuRollStore.setState({ showForm: true, formMode: "edit" });
    waifuApiMocks.waifusUpdate.mockResolvedValue(ok({}));
    await useWaifuRollStore.getState().submitWaifu();
    expect(waifuApiMocks.waifusUpdate).toHaveBeenCalled();

    await expect(
      useWaifuRollStore.getState().submitHusband()
    ).resolves.toMatchObject({ success: false });
    useWaifuRollStore.setState({ editingTwitchId: "t1" });
    waifuApiMocks.husbandsUpdate.mockResolvedValue(ok({}));
    waifuApiMocks.husbandsList.mockResolvedValue(ok([]));
    await useWaifuRollStore.getState().submitHusband();
    expect(waifuApiMocks.husbandsUpdate).toHaveBeenCalledWith(
      "t1",
      expect.anything()
    );
  });

  it("delete/unmerge/upload аудио и сущностей", async () => {
    waifuApiMocks.waifusDelete.mockResolvedValue(ok({}));
    waifuApiMocks.waifusList.mockResolvedValue(ok([]));
    await useWaifuRollStore.getState().deleteWaifu("s1");

    waifuApiMocks.husbandsDelete.mockResolvedValue(ok({}));
    waifuApiMocks.husbandsList.mockResolvedValue(ok([]));
    await useWaifuRollStore.getState().deleteHusband("t1");

    waifuApiMocks.husbandsUnmerge.mockResolvedValue(ok({}));
    await useWaifuRollStore.getState().unmergeHusband("t1");

    waifuApiMocks.audiosDelete.mockResolvedValue(ok({}));
    waifuApiMocks.audiosList.mockResolvedValue(ok([]));
    await useWaifuRollStore.getState().deleteAudio("a1");

    waifuApiMocks.audiosCreate.mockResolvedValue(ok({}));
    await useWaifuRollStore
      .getState()
      .uploadAudio(new File(["x"], "a.mp3"), "a");
    expect(waifuApiMocks.audiosCreate).toHaveBeenCalled();
  });

  it("ошибки мутаций сохраняются в error", async () => {
    waifuApiMocks.waifusDelete.mockRejectedValue(new Error("del fail"));
    await expect(
      useWaifuRollStore.getState().deleteWaifu("s1")
    ).resolves.toMatchObject({ success: false });
    expect(useWaifuRollStore.getState().error).toBe("del fail");
    expect(useWaifuRollStore.getState().isDeleting).toBe(false);
  });
});

describe("useWaifuRollStore — startEdit и сеттеры форм", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      showForm: false,
      formMode: "create",
      editingTwitchId: "prev",
    });
  });

  it("startEditWaifu заполняет форму из DTO", () => {
    const waifu = {
      shikiId: "s1",
      name: "Аска",
      age: 17,
      anime: "Evangelion",
      manga: null,
      imageUrl: "https://example.com/a.png",
      audioId: null,
    } as unknown as Parameters<
      ReturnType<typeof useWaifuRollStore.getState>["startEditWaifu"]
    >[0];
    useWaifuRollStore.getState().startEditWaifu(waifu);
    const s = useWaifuRollStore.getState();
    expect(s.showForm).toBe(true);
    expect(s.formMode).toBe("edit");
    expect(s.editingTwitchId).toBeUndefined();
    expect(s.waifuFormValues).toMatchObject({
      shikiId: "s1",
      name: "Аска",
      anime: "Evangelion",
      manga: "",
      audioId: "",
    });
  });

  it("startEditHusband заполняет форму и editingTwitchId", () => {
    const husband = {
      twitchId: "t-42",
      waifuBrideId: "w1",
      isPrivated: true,
      waifuRollId: "r1",
      whenPrivated: "2024-01-02T03:04:00Z",
      lastWeddingCongratulatedMonths: 3,
    } as unknown as Parameters<
      ReturnType<typeof useWaifuRollStore.getState>["startEditHusband"]
    >[0];
    useWaifuRollStore.getState().startEditHusband(husband);
    const s = useWaifuRollStore.getState();
    expect(s.showForm).toBe(true);
    expect(s.formMode).toBe("edit");
    expect(s.editingTwitchId).toBe("t-42");
    expect(s.husbandFormValues.waifuBrideId).toBe("w1");
    expect(s.husbandFormValues.isPrivated).toBe(true);
    expect(s.husbandFormValues.whenPrivated).toContain("2024-01-02T03:04");
  });

  it("ошибочные ветки мутаций: success=false и исключения", async () => {
    const fail = (message?: string) => ({ data: { success: false, message } });
    useWaifuRollStore.setState({
      waifus: [],
      husbands: [],
      audios: [],
      isLoading: false,
      isSubmitting: false,
      isDeleting: false,
      error: "",
      showForm: true,
      formMode: "create",
      editingTwitchId: "t1",
    });

    waifuApiMocks.waifusList.mockResolvedValue({ data: { success: true } });
    await useWaifuRollStore.getState().loadWaifus();
    expect(useWaifuRollStore.getState().error).toBe("Ошибка загрузки");

    waifuApiMocks.husbandsList.mockRejectedValue(new Error("net down"));
    await useWaifuRollStore.getState().loadHusbands({ showToast: false });
    expect(useWaifuRollStore.getState().error).toBe("net down");

    waifuApiMocks.audiosList.mockResolvedValue(fail("audios down"));
    await expect(
      useWaifuRollStore.getState().loadAudios()
    ).resolves.toMatchObject({ success: false, message: "audios down" });

    waifuApiMocks.waifusCreate.mockResolvedValue(fail("validation"));
    await expect(
      useWaifuRollStore.getState().submitWaifu()
    ).resolves.toMatchObject({ success: false });
    expect(useWaifuRollStore.getState().error).toBe("validation");

    waifuApiMocks.waifusUpdate.mockRejectedValue(new Error("upd fail"));
    useWaifuRollStore.setState({ formMode: "edit" });
    await expect(
      useWaifuRollStore.getState().submitWaifu()
    ).resolves.toMatchObject({ success: false, message: "upd fail" });

    waifuApiMocks.husbandsUpdate.mockResolvedValue(fail("husb bad"));
    await expect(
      useWaifuRollStore.getState().submitHusband()
    ).resolves.toMatchObject({ success: false });
    expect(useWaifuRollStore.getState().error).toBe("husb bad");

    waifuApiMocks.husbandsUpdate.mockRejectedValue(new Error("upd down"));
    await expect(
      useWaifuRollStore.getState().submitHusband()
    ).resolves.toMatchObject({ success: false, message: "upd down" });

    waifuApiMocks.husbandsDelete.mockResolvedValue(fail("del husb"));
    await expect(
      useWaifuRollStore.getState().deleteHusband("t1")
    ).resolves.toMatchObject({ success: false });
    waifuApiMocks.husbandsDelete.mockRejectedValue(new Error("del down"));
    await useWaifuRollStore.getState().deleteHusband("t1");
    expect(useWaifuRollStore.getState().error).toBe("del down");

    waifuApiMocks.husbandsUnmerge.mockResolvedValue(fail("unmerge bad"));
    await expect(
      useWaifuRollStore.getState().unmergeHusband("t1")
    ).resolves.toMatchObject({ success: false });
    waifuApiMocks.husbandsUnmerge.mockRejectedValue(new Error("unmerge down"));
    await useWaifuRollStore.getState().unmergeHusband("t1");
    expect(useWaifuRollStore.getState().error).toBe("unmerge down");

    waifuApiMocks.audiosDelete.mockResolvedValue(fail("audio del"));
    await expect(
      useWaifuRollStore.getState().deleteAudio("a1")
    ).resolves.toMatchObject({ success: false });
    waifuApiMocks.audiosDelete.mockRejectedValue(new Error("audio down"));
    await useWaifuRollStore.getState().deleteAudio("a1");
    expect(useWaifuRollStore.getState().error).toBe("audio down");

    waifuApiMocks.audiosCreate.mockResolvedValue(fail("upload bad"));
    await expect(
      useWaifuRollStore.getState().uploadAudio(new File(["x"], "a.mp3"), "a")
    ).resolves.toMatchObject({ success: false });
    waifuApiMocks.audiosCreate.mockRejectedValue(new Error("upload down"));
    await expect(
      useWaifuRollStore.getState().uploadAudio(new File(["x"], "a.mp3"), "a")
    ).resolves.toMatchObject({ success: false, message: "upload down" });

    waifuApiMocks.waifusDelete.mockResolvedValue(fail("waifu del"));
    await expect(
      useWaifuRollStore.getState().deleteWaifu("s1")
    ).resolves.toMatchObject({ success: false });
    expect(useWaifuRollStore.getState().isDeleting).toBe(false);
  });

  it("setWaifuFormValues / setHusbandFormValues заменяют значения", () => {
    const w = useWaifuRollStore.getState().waifuFormValues;
    useWaifuRollStore.getState().setWaifuFormValues({ ...w, name: "Новое" });
    expect(useWaifuRollStore.getState().waifuFormValues.name).toBe("Новое");
    const h = useWaifuRollStore.getState().husbandFormValues;
    useWaifuRollStore
      .getState()
      .setHusbandFormValues({ ...h, waifuBrideId: "w9" });
    expect(useWaifuRollStore.getState().husbandFormValues.waifuBrideId).toBe(
      "w9"
    );
  });
});
