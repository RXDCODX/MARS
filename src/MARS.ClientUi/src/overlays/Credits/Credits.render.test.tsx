import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it, vi } from "vitest";

vi.mock("@/shared/api", () => ({
  RxdcodxViewers: class {
    public async rxdcodxViewersAllList() {
      return {
        data: {
          data: [],
        },
      };
    }
  },
  TwitchUsers: class {
    public async twitchUsersStreamerList() {
      return {
        data: {
          success: true,
          data: null,
        },
      };
    }
  },
}));

vi.mock("@/shared/stores/twitchStore", () => ({
  useTwitchStore: () => ({
    getStreamerInfo: async () => null,
    getStreamerChatColor: async () => "#FFFFFF",
  }),
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => createElement("div", { "data-testid": "announce" }),
}));

import Credits from "./Credits";

describe("Credits render smoke", () => {
  it("SSR-renders without crashing", () => {
    const markup = renderToStaticMarkup(createElement(Credits));

    expect(markup).toBeTruthy();
    expect(markup.length).toBeGreaterThan(0);
  });
});
