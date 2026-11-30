import { describe, expect, it } from "vitest";

import { getTitle } from "./helper";

describe("getTitle", () => {
  it("returns the anime source when anime is present", () => {
    expect(
      getTitle({
        waifu: { anime: "Аяка", manga: "" },
      } as never)
    ).toBe("из аниме Аяка");
  });

  it("returns the manga source when anime is missing", () => {
    expect(
      getTitle({
        waifu: { anime: "", manga: "Манга" },
      } as never)
    ).toBe("из манги Манга");
  });

  it("returns a neutral source when both anime and manga are missing", () => {
    expect(
      getTitle({
        waifu: { anime: "", manga: "" },
      } as never)
    ).toBe("произведение неизвестно");
  });
});
