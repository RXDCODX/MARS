import { beforeEach, describe, expect, it, vi } from "vitest";

import { helloVideosApi, type HelloVideoUser } from "@/shared/api/helloVideos";

import { useHelloVideoStore } from "./useHelloVideoStore";

vi.mock("@/shared/api/helloVideos", () => ({
  helloVideosApi: {
    list: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    remove: vi.fn(),
    test: vi.fn(),
    twitchUsers: vi.fn(),
    media: vi.fn(),
  },
}));

const user = (overrides: Partial<HelloVideoUser> = {}): HelloVideoUser => ({
  id: "row-1",
  twitchId: "42",
  displayName: "Pyro",
  userLogin: "pyro",
  mediaInfoId: "media-1",
  isEnabled: true,
  lastTimeNotif: "2000-01-01T00:00:00Z",
  consecutiveFailures: 0,
  ...overrides,
});

describe("useHelloVideoStore", () => {
  const api = vi.mocked(helloVideosApi);

  beforeEach(() => {
    vi.clearAllMocks();
    useHelloVideoStore.setState({ users: [], isLoading: false, error: null });
  });

  it("загружает список", async () => {
    api.list.mockResolvedValue([user()]);

    await useHelloVideoStore.getState().load();

    expect(useHelloVideoStore.getState().users).toHaveLength(1);
    expect(useHelloVideoStore.getState().isLoading).toBe(false);
  });

  it("сохраняет ошибку загрузки", async () => {
    api.list.mockRejectedValue(new Error("сервис недоступен"));

    await expect(useHelloVideoStore.getState().load()).rejects.toThrow(
      "сервис недоступен"
    );

    expect(useHelloVideoStore.getState().error).toBe("сервис недоступен");
  });

  it("добавляет строку", async () => {
    api.create.mockResolvedValue(user());

    await useHelloVideoStore.getState().create({
      twitchId: "42",
      mediaInfoId: "media-1",
      isEnabled: true,
    });

    expect(useHelloVideoStore.getState().users).toEqual([user()]);
  });

  it("заменяет строку при изменении", async () => {
    useHelloVideoStore.setState({ users: [user()] });
    api.update.mockResolvedValue(user({ mediaInfoId: "media-2" }));

    await useHelloVideoStore
      .getState()
      .update("row-1", { mediaInfoId: "media-2", isEnabled: false });

    expect(useHelloVideoStore.getState().users[0].mediaInfoId).toBe("media-2");
  });

  it("удаляет строку", async () => {
    useHelloVideoStore.setState({ users: [user()] });
    api.remove.mockResolvedValue(undefined);

    await useHelloVideoStore.getState().remove("row-1");

    expect(useHelloVideoStore.getState().users).toEqual([]);
  });

  it("возвращает идентификатор попытки ручного теста", async () => {
    api.test.mockResolvedValue({ attemptId: "attempt-1" });

    await expect(useHelloVideoStore.getState().test("row-1")).resolves.toBe(
      "attempt-1"
    );
  });
});
