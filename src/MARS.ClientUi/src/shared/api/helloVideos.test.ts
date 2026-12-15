import axios from "axios";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { helloVideosApi } from "./helloVideos";

vi.mock("axios", () => ({
  default: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn(),
  },
}));

const mocked = vi.mocked(axios);

describe("helloVideosApi", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("list/create/update/remove/test/twitchUsers/media делегируют в axios", async () => {
    mocked.get.mockResolvedValue({
      data: { success: true, data: [{ id: "1" }] },
    });
    await expect(helloVideosApi.list()).resolves.toEqual([{ id: "1" }]);
    await expect(helloVideosApi.twitchUsers()).resolves.toEqual([{ id: "1" }]);
    await expect(helloVideosApi.media()).resolves.toEqual([{ id: "1" }]);

    mocked.post.mockResolvedValue({
      data: { success: true, data: { id: "2" } },
    });
    await expect(
      helloVideosApi.create({
        twitchId: "t",
        mediaInfoId: "m",
        isEnabled: true,
      })
    ).resolves.toEqual({ id: "2" });
    await expect(helloVideosApi.test("2")).resolves.toEqual({ id: "2" });

    mocked.put.mockResolvedValue({
      data: { success: true, result: { id: "3" } },
    });
    await expect(
      helloVideosApi.update("3", { mediaInfoId: "m", isEnabled: false })
    ).resolves.toEqual({ id: "3" });

    mocked.delete.mockResolvedValue({ data: { success: true, data: true } });
    await expect(helloVideosApi.remove("3")).resolves.toBeUndefined();
  });

  it("бросает при неуспешном конверте", async () => {
    mocked.get.mockResolvedValue({
      data: { success: false, errorMessage: "nope" },
    });
    await expect(helloVideosApi.list()).rejects.toThrow("nope");
  });
});
